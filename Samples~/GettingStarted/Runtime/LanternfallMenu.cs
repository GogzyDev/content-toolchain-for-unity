using System.Collections.Generic;
using System.Linq;
using Unity.Loading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// The sample's menu: the zones, items and weapons of every registered content directory, loaded with the package's
    /// loaders. It's the only script in the boot scene, the one scene in the player's scene list; everything it shows
    /// comes from content directories (or, in Play mode with project content, straight from the project).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>Zones</b> and <b>items</b> are roots: <see cref="ContentLoader{T}"/> lists them, and they stay loaded
    /// with their directory. A zone's scene loads by id when you enter (<see cref="ZoneScenes"/>).</item>
    /// <item><b>Weapons</b> are indexed: <see cref="IndexedContentLoader{T}"/> lists, filters and sorts them from the
    /// index, and loads only the one you select, releasing it when you select another.</item>
    /// <item>Icons are <see cref="Loadable{T}"/> references, loaded while they're shown and released afterwards.</item>
    /// <item>The loaders follow directories as they come and go: <b>Remove</b> and <b>Add</b> in the footer unregister
    /// and register the Sunken Shrine (with built content), and every list updates.</item>
    /// </list>
    /// </remarks>
    [RequireComponent(typeof(UIDocument))]
    public sealed class LanternfallMenu : MonoBehaviour
    {
        private const string k_DlcBuildName = "SunkenShrine";
        private const string k_DlcDisplayName = "The Sunken Shrine";
        private const string k_Hidden = "lf-hidden";

        private ContentLoader<ZoneDefinition> m_Zones;
        private ContentLoader<ItemDefinition> m_Items;
        private IndexedContentLoader<WeaponDefinition> m_Weapons;

        private VisualElement m_Root;
        private Label m_Status;
        private Button m_DlcButton;
        private string m_Page = "zones";

        // Armory state: the filter, the sort, and the one weapon that's loaded, with its icon.
        private DamageType? m_Filter;
        private bool m_StrongestFirst;
        private ContentIndexEntry? m_Selected;
        private Loadable<Sprite> m_SelectedIcon;
        private bool m_HoldsSelectedIcon;
        private int m_Selection;

        // Satchel state: the icons loaded while the page is open.
        private readonly List<Loadable<Sprite>> m_ItemIcons = new List<Loadable<Sprite>>();

        private Scene m_Zone;
        private string m_DlcPath;

        private async void Start()
        {
            m_Root = GetComponent<UIDocument>().rootVisualElement;
            m_Status = m_Root.Q<Label>("status");
            m_DlcButton = m_Root.Q<Button>("toggle-dlc");
            m_DlcButton.clicked += ToggleDlc;
            m_Root.Q<Button>("leave").clicked += LeaveZone;
            foreach (string page in new[] { "zones", "armory", "satchel" })
            {
                m_Root.Q<Button>("tab-" + page).clicked += () => ShowPage(page);
            }

            m_Root.Q<Toggle>("strongest-first").RegisterValueChangedCallback(change =>
            {
                m_StrongestFirst = change.newValue;
                RefreshArmory();
            });
            BuildFilters();

            // Shipped directories register before the first scene loads; scanned ones (the DLC) may still be on their
            // way. Loaders wait for this themselves, but waiting here keeps the loading text up until everything's in.
            SetVisible("loading", true);
            await ContentDirectories.WaitUntilReadyAsync();
            if (this == null)
            {
                return;
            }

            m_Zones = new ContentLoader<ZoneDefinition>();
            m_Items = new ContentLoader<ItemDefinition>();
            m_Weapons = new IndexedContentLoader<WeaponDefinition>();
            m_Zones.Changed += RefreshZones;
            m_Items.Changed += RefreshSatchel;
            m_Weapons.Changed += OnWeaponsChanged;
            ContentDirectories.Added += OnDirectoriesChanged;
            ContentDirectories.Removed += OnDirectoriesChanged;

            SetVisible("loading", false);
            ShowPage(m_Page);
            RefreshZones();
            RefreshArmory();
            OnDirectoriesChanged(null);
        }

        private void OnDestroy()
        {
            ContentDirectories.Added -= OnDirectoriesChanged;
            ContentDirectories.Removed -= OnDirectoriesChanged;
            ReleaseItemIcons();
            ReleaseSelection();

            // Disposing a loader releases what it loaded and stops it following directory changes.
            m_Zones?.Dispose();
            m_Items?.Dispose();
            m_Weapons?.Dispose();
        }

        private void ShowPage(string page)
        {
            m_Page = page;
            foreach (string name in new[] { "zones", "armory", "satchel" })
            {
                SetVisible("page-" + name, name == page);
                m_Root.Q<Button>("tab-" + name).EnableInClassList("lf-tab--selected", name == page);
            }

            // Item icons are loaded only while the Satchel is open.
            if (page == "satchel")
            {
                RefreshSatchel();
            }
            else
            {
                ReleaseItemIcons();
            }
        }

        // --- Zones: roots, and a scene loaded by id -------------------------------------------------------------

        private void RefreshZones()
        {
            ScrollView list = m_Root.Q<ScrollView>("zones");
            list.Clear();
            foreach (ZoneDefinition zone in m_Zones.Roots.OrderBy(z => z.RecommendedLevel))
            {
                var card = new VisualElement();
                card.AddToClassList("lf-card");
                card.Add(Text(zone.DisplayName, "lf-card__title"));
                card.Add(Text($"Recommended level {zone.RecommendedLevel}", "lf-card__meta"));
                card.Add(Text(zone.Description, "lf-card__text"));
                var enter = new Button(() => EnterZone(zone)) { text = "Enter" };
                enter.AddToClassList("lf-button");
                card.Add(enter);
                list.Add(card);
            }
        }

        // Button handlers are async void, so Unity logs anything they throw; an unawaited Awaitable would hide it.
        private async void EnterZone(ZoneDefinition zone)
        {
            SetVisible("menu", false);
            SetVisible("loading", true);
            m_Zone = await ZoneScenes.LoadAsync(zone.Scene);
            SetVisible("loading", false);
            m_Root.Q<Label>("zone-title").text = zone.DisplayName;
            SetVisible("zone-hud", true);
        }

        private async void LeaveZone()
        {
            SetVisible("zone-hud", false);
            if (m_Zone.IsValid() && m_Zone.isLoaded)
            {
                await SceneManager.UnloadSceneAsync(m_Zone);
            }

            m_Zone = default;
            SetVisible("menu", true);
        }

        // --- Armory: an index, queried without loading weapons ---------------------------------------------------

        private void BuildFilters()
        {
            VisualElement filters = m_Root.Q("filters");
            filters.Add(FilterButton("All", null));
            foreach (DamageType type in System.Enum.GetValues(typeof(DamageType)))
            {
                filters.Add(FilterButton(type.ToString(), type));
            }
        }

        private Button FilterButton(string label, DamageType? type)
        {
            var button = new Button { text = label, userData = type };
            button.AddToClassList("lf-filter");
            button.clicked += () =>
            {
                m_Filter = type;
                RefreshArmory();
            };
            return button;
        }

        private void RefreshArmory()
        {
            if (m_Weapons == null)
            {
                return;
            }

            foreach (Button filter in m_Root.Q("filters").Children().OfType<Button>())
            {
                filter.EnableInClassList("lf-filter--selected", Equals(filter.userData, m_Filter));
            }

            // Where reads the index's damage type column; no weapon is loaded to answer it.
            IEnumerable<ContentIndexEntry> entries = m_Filter is DamageType type
                ? m_Weapons.Where<DamageType>(WeaponDefinition.DAMAGE_TYPE_COLUMN, value => value == type)
                : m_Weapons.All;
            entries = m_StrongestFirst
                ? entries.OrderByDescending(entry => entry.GetValue<int>(WeaponDefinition.DAMAGE_COLUMN))
                : entries.OrderBy(entry => entry.GetValue<string>(ItemDefinition.DISPLAY_NAME_COLUMN));

            ScrollView list = m_Root.Q<ScrollView>("weapons");
            list.Clear();
            foreach (ContentIndexEntry entry in entries)
            {
                var row = new Button(() => Select(entry));
                row.AddToClassList("lf-row");
                row.EnableInClassList("lf-row--selected", m_Selected is ContentIndexEntry selected && selected.Id.Equals(entry.Id));
                row.Add(Text(entry.GetValue<string>(ItemDefinition.DISPLAY_NAME_COLUMN), "lf-row__name"));
                DamageType damageType = entry.GetValue<DamageType>(WeaponDefinition.DAMAGE_TYPE_COLUMN);
                row.Add(Text(damageType.ToString(), "lf-chip", "lf-chip--" + damageType.ToString().ToLowerInvariant()));
                row.Add(Text(entry.GetValue<int>(WeaponDefinition.DAMAGE_COLUMN).ToString(), "lf-row__value"));
                list.Add(row);
            }

            m_Root.Q<Label>("armory-count").text = $"{m_Weapons.Count} weapons in the index · {(m_Selected.HasValue ? 1 : 0)} loaded";
        }

        private async void Select(ContentIndexEntry entry)
        {
            int selection = ++m_Selection;
            ReleaseSelection();
            m_Selected = entry;
            RefreshArmory();

            // Loading by entry; with a key, it's m_Weapons.LoadAsync("ember-blade").
            WeaponDefinition weapon = await m_Weapons.LoadAsync(entry);
            Sprite icon = null;
            Loadable<Sprite> iconReference = weapon != null ? weapon.Icon : default;
            if (weapon != null && iconReference.LoadableObjectId.IsValid)
            {
                icon = await iconReference.LoadAsync();
            }

            if (selection != m_Selection || this == null)
            {
                // Another weapon was selected meanwhile; that selection released the weapon, so release the icon.
                if (icon != null)
                {
                    iconReference.Release();
                }

                return;
            }

            if (icon != null)
            {
                m_SelectedIcon = iconReference;
                m_HoldsSelectedIcon = true;
            }

            ShowWeapon(weapon, icon);
        }

        private void ShowWeapon(WeaponDefinition weapon, Sprite icon)
        {
            VisualElement detail = m_Root.Q("weapon-detail");
            detail.Clear();
            if (weapon == null)
            {
                detail.Add(Text("Select a weapon. It's loaded only then, with its icon.", "lf-card__text"));
                return;
            }

            var picture = new VisualElement();
            picture.AddToClassList("lf-detail__icon");
            picture.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            detail.Add(picture);
            detail.Add(Text(weapon.DisplayName, "lf-detail__name", "lf-rarity--" + weapon.Rarity.ToString().ToLowerInvariant()));
            detail.Add(Text($"{weapon.Rarity} · {weapon.DamageType} · {weapon.Damage} damage · {weapon.AttackRate.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} attacks per second", "lf-card__meta"));
            detail.Add(Text(weapon.Description, "lf-card__text"));
            detail.Add(Text($"Loaded from the index by its key, '{weapon.Id}'.", "lf-hint"));
        }

        private void ReleaseSelection()
        {
            if (m_HoldsSelectedIcon)
            {
                m_SelectedIcon.Release();
                m_HoldsSelectedIcon = false;
            }

            if (m_Selected is ContentIndexEntry selected && m_Weapons != null)
            {
                m_Weapons.Release(selected);
            }

            m_Selected = null;
        }

        private void OnWeaponsChanged()
        {
            // A directory came or went, so the index entries changed; the old selection may be gone.
            ReleaseSelection();
            ShowWeapon(null, null);
            RefreshArmory();
        }

        // --- Satchel: roots with Loadable icons -------------------------------------------------------------------

        private void RefreshSatchel()
        {
            if (m_Items == null || m_Page != "satchel")
            {
                return;
            }

            ReleaseItemIcons();
            ScrollView grid = m_Root.Q<ScrollView>("items");
            grid.Clear();
            foreach (ItemDefinition item in m_Items.Roots.OrderByDescending(i => i.Rarity).ThenBy(i => i.DisplayName))
            {
                var card = new VisualElement();
                card.AddToClassList("lf-item");
                var picture = new VisualElement();
                picture.AddToClassList("lf-item__icon");
                card.Add(picture);
                card.Add(Text(item.DisplayName, "lf-item__name", "lf-rarity--" + item.Rarity.ToString().ToLowerInvariant()));
                card.Add(Text(item.Description, "lf-card__text"));
                grid.Add(card);
                LoadIcon(item.Icon, picture);
            }
        }

        private async void LoadIcon(Loadable<Sprite> icon, VisualElement picture)
        {
            if (!icon.LoadableObjectId.IsValid)
            {
                return;
            }

            m_ItemIcons.Add(icon);
            Sprite sprite = await icon.LoadAsync();
            if (sprite != null && picture.panel != null)
            {
                picture.style.backgroundImage = new StyleBackground(sprite);
            }
        }

        private void ReleaseItemIcons()
        {
            foreach (Loadable<Sprite> icon in m_ItemIcons)
            {
                icon.Release();
            }

            m_ItemIcons.Clear();
        }

        // --- Directories: what's registered, and the DLC coming and going -------------------------------------------

        private void OnDirectoriesChanged(ContentDirectory _)
        {
            ContentDirectory dlc = ContentDirectories.Find(k_DlcBuildName);
            if (dlc != null)
            {
                m_DlcPath = dlc.Path;
            }

            if (ContentDirectories.UsesProjectContent)
            {
                m_Status.text = "Content comes straight from the project. Build it and switch Play mode content to Built Content to load it from content directories.";
            }
            else
            {
                IEnumerable<string> names = ContentDirectories.Registered.Select(d => $"{d.BuildName} ({d.Source.ToString().ToLowerInvariant()})");
                m_Status.text = ContentDirectories.Registered.Count > 0
                    ? "Content directories: " + string.Join(", ", names)
                    : "No content directories are registered. Build the content profiles, or check the player's log.";
            }

            foreach (string error in ContentDirectories.Errors)
            {
                m_Status.text += "\n" + error;
            }

            // The project backend has nothing to register, so the button appears only with built content.
            m_DlcButton.EnableInClassList(k_Hidden, ContentDirectories.UsesProjectContent || m_DlcPath == null);
            m_DlcButton.text = dlc != null ? $"Remove {k_DlcDisplayName}" : $"Add {k_DlcDisplayName}";
        }

        private void ToggleDlc()
        {
            ContentDirectory dlc = ContentDirectories.Find(k_DlcBuildName);
            if (dlc == null)
            {
                ContentDirectories.Register(m_DlcPath);
                return;
            }

            // Release what came from it first; unregistering a directory while its content is loaded warns.
            ReleaseSelection();
            ReleaseItemIcons();
            ContentDirectories.Unregister(dlc);
        }

        // --- Helpers ----------------------------------------------------------------------------------------------

        private void SetVisible(string name, bool visible)
        {
            m_Root.Q(name).EnableInClassList(k_Hidden, !visible);
        }

        private static Label Text(string text, params string[] classes)
        {
            var label = new Label(text);
            foreach (string name in classes)
            {
                label.AddToClassList(name);
            }

            return label;
        }
    }
}
