using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// The sample's menu. Festivals lists the registered festival packs and the ones skipped because they aren't owned,
    /// with a Buy button that registers them. Lanterns lists every lantern from the index and lights (loads) the one
    /// you pick through <see cref="LimitedLanternLoader"/>, which keeps only the last three lit.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class FestivalMenu : MonoBehaviour
    {
        private const int k_LitAtOnce = 3;
        private const string k_Hidden = "fe-hidden";

        private ContentLoader<FestivalPack> m_Packs;
        private LimitedLanternLoader m_Lanterns;
        private readonly Dictionary<string, FestivalLantern> m_Lit = new Dictionary<string, FestivalLantern>();

        private VisualElement m_FestivalList;
        private VisualElement m_LanternList;
        private Label m_LitLabel;
        private Label m_Status;

        private async void Start()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_FestivalList = root.Q("festivals");
            m_LanternList = root.Q("lanterns");
            m_LitLabel = root.Q<Label>("lit");
            m_Status = root.Q<Label>("status");
            m_Status.text = "Registering content…";

            await ContentDirectories.WaitUntilReadyAsync();
            if (this == null)
            {
                return;
            }

            m_Packs = new ContentLoader<FestivalPack>();
            m_Lanterns = new LimitedLanternLoader(k_LitAtOnce);
            m_Packs.Changed += Refresh;
            m_Lanterns.Changed += Refresh;
            ContentDirectories.Added += OnDirectoriesChanged;
            ContentDirectories.Removed += OnDirectoriesChanged;
            Refresh();
        }

        private void OnDestroy()
        {
            ContentDirectories.Added -= OnDirectoriesChanged;
            ContentDirectories.Removed -= OnDirectoriesChanged;
            m_Packs?.Dispose();
            m_Lanterns?.Dispose();
        }

        private void OnDirectoriesChanged(ContentDirectory directory)
        {
            Refresh();
        }

        private void Refresh()
        {
            RefreshFestivals();
            RefreshLanterns();
            RefreshStatus();
        }

        private void RefreshFestivals()
        {
            m_FestivalList.Clear();
            foreach (FestivalPack pack in m_Packs.Roots.OrderBy(p => p.DisplayName))
            {
                VisualElement card = Card(pack.DisplayName, pack.Color, ContentDirectories.UsesProjectContent ? "From the project" : "Owned · registered");
                card.Add(Text(pack.Description, "fe-card__text"));
                m_FestivalList.Add(card);
            }

            // Skipped directories were never registered, so nothing of theirs is loaded: only the id from the metadata.
            foreach (KeyValuePair<string, string> skipped in FestivalOwnership.Skipped.OrderBy(s => s.Key))
            {
                VisualElement card = Card(skipped.Key, new Color(0.5f, 0.5f, 0.55f), "Not owned · skipped");
                card.AddToClassList("fe-card--locked");
                card.Add(Text($"Its directory was skipped by FestivalOwnership: {skipped.Value}", "fe-card__text"));
                string festival = skipped.Key;
                var buy = new Button(() => Buy(festival)) { text = "Buy" };
                buy.AddToClassList("fe-button");
                card.Add(buy);
                m_FestivalList.Add(card);
            }
        }

        private void RefreshLanterns()
        {
            // Forget lanterns the loader released: put out by a newer one, or gone with their directory.
            HashSet<string> loaded = m_Lanterns.Loaded.Select(entry => entry.Id.ToString()).ToHashSet();
            foreach (string id in m_Lit.Keys.Where(id => !loaded.Contains(id)).ToList())
            {
                m_Lit.Remove(id);
            }

            m_LanternList.Clear();
            foreach (ContentIndexEntry entry in m_Lanterns.All.OrderBy(e => e.GetValue<string>(FestivalLantern.DISPLAY_NAME_COLUMN)))
            {
                ContentIndexEntry lantern = entry;
                var button = new Button(() => Light(lantern)) { text = entry.GetValue<string>(FestivalLantern.DISPLAY_NAME_COLUMN) };
                button.AddToClassList("fe-lantern");
                if (m_Lit.TryGetValue(entry.Id.ToString(), out FestivalLantern lit))
                {
                    button.AddToClassList("fe-lantern--lit");
                    button.style.borderBottomColor = lit.Light;
                    button.tooltip = lit.Description;
                }

                m_LanternList.Add(button);
            }

            IEnumerable<string> names = m_Lanterns.Loaded.Select(e => m_Lit.TryGetValue(e.Id.ToString(), out FestivalLantern l) ? l.DisplayName : "…");
            m_LitLabel.text = m_Lanterns.Loaded.Count == 0
                ? $"Pick a lantern to light it. {m_Lanterns.Count} lanterns are in the index; none is loaded."
                : $"Lit, oldest first ({m_Lanterns.Loaded.Count} of at most {k_LitAtOnce} loaded): {string.Join(", ", names)}";
        }

        private void RefreshStatus()
        {
            if (ContentDirectories.UsesProjectContent)
            {
                m_Status.text = "Content comes straight from the project, so nothing is skipped. Build the festival profiles and "
                    + "switch Play mode content to Built Content to see Frostfall skipped until you buy it.";
                return;
            }

            IEnumerable<string> registered = ContentDirectories.Registered.Select(d => $"{d.BuildName} ({d.Source.ToString().ToLowerInvariant()})");
            m_Status.text = "Content directories: " + string.Join(", ", registered)
                + (FestivalOwnership.Skipped.Count > 0 ? $" · skipped: {string.Join(", ", FestivalOwnership.Skipped.Keys)}" : string.Empty);
        }

        private async void Light(ContentIndexEntry entry)
        {
            FestivalLantern lantern = await m_Lanterns.LoadAsync(entry);
            m_Lit[entry.Id.ToString()] = lantern;
            RefreshLanterns();
        }

        private void Buy(string festival)
        {
            // Registering raises Added, and the loaders' Changed, which refresh the menu.
            if (FestivalOwnership.Buy(festival) == null)
            {
                Refresh();
            }
        }

        private static VisualElement Card(string title, Color color, string meta)
        {
            var card = new VisualElement();
            card.AddToClassList("fe-card");
            card.style.borderLeftColor = color;
            card.Add(Text(title, "fe-card__title"));
            card.Add(Text(meta, "fe-card__meta"));
            return card;
        }

        private static Label Text(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
