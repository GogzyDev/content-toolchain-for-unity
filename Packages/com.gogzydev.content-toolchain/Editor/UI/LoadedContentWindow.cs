using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Networking.PlayerConnection;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Shows what content is registered and loaded right now, and which loader holds each object, in Play mode and in a
    /// connected development player, so leaks (objects no loader holds) and unexpected loads can be found while the game
    /// runs. It polls a <see cref="ContentSnapshot"/>: taken directly in Play mode, requested over the player connection
    /// from a player.
    /// </summary>
    internal sealed class LoadedContentWindow : EditorWindow
    {
        private const int k_PlayMode = -1;
        private const string k_Title = "Loaded Content";

        private sealed class Row
        {
            public string Title;
            public string Detail;
            public string Badge;
            public string Tooltip;
            public Texture Icon;
            public bool Group;
            public bool Warning;
            public ulong Id;
        }

        private readonly Dictionary<string, Texture> m_Icons = new Dictionary<string, Texture>();
        private Label m_Title;
        private Label m_Subtitle;
        private Image m_StatusIcon;
        private VisualElement m_Messages;
        private TreeView m_Tree;
        private Label m_Empty;
        private ToolbarMenu m_TargetMenu;
        private ToolbarToggle m_ByDirectory;
        private ToolbarToggle m_ByLoader;
        private ToolbarSearchField m_Search;
        private int? m_ChosenTarget;
        private int m_Target = k_PlayMode;
        private ContentSnapshot m_Snapshot;
        private string m_ShownJson;
        private double m_LastAnswer;

        [MenuItem("Window/Analysis/Loaded Content")]
        public static void Open()
        {
            GetWindow<LoadedContentWindow>(k_Title).minSize = new Vector2(360, 220);
        }

        private void OnEnable()
        {
            EditorConnection.instance.Register(ContentSnapshot.SNAPSHOT_MESSAGE, OnSnapshot);
        }

        private void OnDisable()
        {
            // Register only, never Initialize: that would drop Unity's own player connection handlers.
            EditorConnection.instance.Unregister(ContentSnapshot.SNAPSHOT_MESSAGE, OnSnapshot);
        }

        private void CreateGUI()
        {
            titleContent = new GUIContent(k_Title, AssetPreview.GetMiniTypeThumbnail(typeof(ContentProfile)));
            PackageStyles.Add(rootVisualElement, "Common", "Windows");

            var toolbar = new Toolbar();
            m_TargetMenu = new ToolbarMenu { tooltip = "Where the content is: editor Play mode, or a development player connected in the Console window's player menu." };
            toolbar.Add(m_TargetMenu);
            m_ByDirectory = new ToolbarToggle { text = "Directories", value = true, tooltip = "Each registered directory with its roots and the objects loaded from it." };
            m_ByLoader = new ToolbarToggle { text = "Loaders", tooltip = "Each live loader with the objects it holds, and the objects no loader holds." };
            m_ByDirectory.RegisterValueChangedCallback(e => SetView(e.newValue));
            m_ByLoader.RegisterValueChangedCallback(e => SetView(!e.newValue));
            toolbar.Add(m_ByDirectory);
            toolbar.Add(m_ByLoader);
            toolbar.Add(new ToolbarSpacer { flex = true });
            m_Search = new ToolbarSearchField { tooltip = "Show the objects whose name or type contains this." };
            m_Search.RegisterValueChangedCallback(_ => Rebuild());
            toolbar.Add(m_Search);
            rootVisualElement.Add(toolbar);

            var header = new VisualElement().WithClass("ct-report__header").WithClass("ct-loaded__header");
            m_StatusIcon = new Image().WithClass("ct-report__icon");
            header.Add(m_StatusIcon);
            var titles = new VisualElement().WithClass("ct-report__titles");
            m_Title = new Label().WithClass("ct-report__title");
            m_Subtitle = new Label().WithClass("ct-report__subtitle");
            titles.Add(m_Title);
            titles.Add(m_Subtitle);
            header.Add(titles);
            rootVisualElement.Add(header);
            m_Messages = new VisualElement().WithClass("ct-loaded__messages");
            rootVisualElement.Add(m_Messages);

            m_Tree = new TreeView { fixedItemHeight = 20, selectionType = SelectionType.Single, viewDataKey = "ct-loaded-tree", makeItem = MakeRow, bindItem = BindRow }.WithClass("ct-loaded__tree");
            m_Tree.selectionChanged += OnSelected;
            rootVisualElement.Add(m_Tree);
            m_Empty = new Label().WithClass("ct-window__empty");
            rootVisualElement.Add(m_Empty);

            rootVisualElement.schedule.Execute(Poll).Every(500);
            Poll();
        }

        private void Choose(int target)
        {
            m_ChosenTarget = target;
            m_ShownJson = null;
            Poll();
        }

        private void SetView(bool byDirectory)
        {
            m_ByDirectory.SetValueWithoutNotify(byDirectory);
            m_ByLoader.SetValueWithoutNotify(!byDirectory);
            Rebuild();
        }

        private void Poll()
        {
            List<ConnectedPlayer> players = EditorConnection.instance.ConnectedPlayers;
            UpdateTargetMenu(players);

            // Until the user picks, follow what's running: Play mode, else the first connected player.
            int target = m_ChosenTarget ?? (EditorApplication.isPlaying || players.Count == 0 ? k_PlayMode : players[0].playerId);
            if (target != k_PlayMode && players.All(p => p.playerId != target))
            {
                m_ChosenTarget = null;
                target = k_PlayMode;
            }

            if (target != m_Target)
            {
                m_Target = target;
                m_Snapshot = null;
                m_ShownJson = null;
            }

            if (m_Target == k_PlayMode)
            {
                m_TargetMenu.text = "Play Mode";
                Show(EditorApplication.isPlaying ? ContentSnapshot.Take() : null);
                return;
            }

            ConnectedPlayer player = players.First(p => p.playerId == m_Target);
            m_TargetMenu.text = player.name;
            EditorConnection.instance.Send(ContentSnapshot.REQUEST_MESSAGE, Array.Empty<byte>(), m_Target);
            if (m_Snapshot == null)
            {
                Show(null);
            }
        }

        private void UpdateTargetMenu(List<ConnectedPlayer> players)
        {
            m_TargetMenu.menu.ClearItems();
            m_TargetMenu.menu.AppendAction("Play Mode", _ => Choose(k_PlayMode), _ => m_Target == k_PlayMode ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            foreach (ConnectedPlayer player in players)
            {
                int id = player.playerId;
                m_TargetMenu.menu.AppendAction(player.name, _ => Choose(id), _ => m_Target == id ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }

            if (players.Count == 0)
            {
                m_TargetMenu.menu.AppendAction("No Development Player Connected", null, DropdownMenuAction.Status.Disabled);
            }
        }

        private void OnSnapshot(MessageEventArgs args)
        {
            if (args.playerId != m_Target)
            {
                return;
            }

            m_LastAnswer = EditorApplication.timeSinceStartup;
            Show(JsonUtility.FromJson<ContentSnapshot>(Encoding.UTF8.GetString(args.data)));
        }

        private void Show(ContentSnapshot snapshot)
        {
            if (m_Tree == null)
            {
                return;
            }

            string json = snapshot == null ? null : JsonUtility.ToJson(snapshot);
            if (json != null && json == m_ShownJson)
            {
                return;
            }

            m_ShownJson = json;
            m_Snapshot = snapshot;
            ShowHeader();
            Rebuild();
        }

        private void ShowHeader()
        {
            m_Messages.Clear();
            ContentSnapshot snapshot = m_Snapshot;
            if (snapshot == null)
            {
                m_StatusIcon.image = EditorGUIUtility.IconContent("console.infoicon").image;
                m_Title.text = m_Target == k_PlayMode ? "Not in Play mode" : "Waiting for the player";
                m_Subtitle.text = m_Target == k_PlayMode
                    ? "Enter Play mode, or connect a development player in the Console window's player menu."
                    : "Requested a snapshot; a player built before the Loaded Content window existed, or a release build, doesn't answer.";
                return;
            }

            int loaded = snapshot.directories.Sum(d => d.loaded.Count);
            string where = m_Target == k_PlayMode ? (snapshot.projectContent ? "Play mode · project content" : "Play mode · built content") : $"Player · {snapshot.player}";
            m_StatusIcon.image = EditorGUIUtility.IconContent(snapshot.errors.Count > 0 ? "console.erroricon" : snapshot.ready ? "GreenCheckmark" : "console.warnicon").image;
            m_Title.text = snapshot.waitingForStart ? "Waiting for ContentDirectories.StartAsync()" : snapshot.ready ? where : "Starting";
            m_Subtitle.text = snapshot.projectContent
                ? $"No directories: loads come straight from the project · {snapshot.loaders.Count} {Plural(snapshot.loaders.Count, "loader")}"
                : $"{snapshot.directories.Count} {Plural(snapshot.directories.Count, "directory", "directories")} · {loaded} loaded {Plural(loaded, "object")} · {snapshot.loaders.Count} {Plural(snapshot.loaders.Count, "loader")}";
            foreach (string error in snapshot.errors)
            {
                m_Messages.Add(new HelpBox(error, HelpBoxMessageType.Error));
            }
        }

        private void Rebuild()
        {
            if (m_Tree == null)
            {
                return;
            }

            var items = new List<TreeViewItemData<Row>>();
            if (m_Snapshot != null)
            {
                if (m_ByDirectory.value)
                {
                    AddDirectories(items);
                }
                else
                {
                    AddLoaders(items);
                }
            }

            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            bool empty = items.Count == 0;
            m_Tree.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            m_Empty.style.display = empty && m_Snapshot != null ? DisplayStyle.Flex : DisplayStyle.None;
            m_Empty.text = !string.IsNullOrEmpty(m_Search.value) ? "Nothing matches the search."
                : m_ByDirectory.value ? (m_Snapshot != null && m_Snapshot.projectContent ? "Play mode uses project content, so no directory is registered. See what loaders hold under Loaders." : "No content directory is registered.")
                : "No loader is alive.";
        }

        private void AddDirectories(List<TreeViewItemData<Row>> items)
        {
            Dictionary<ulong, string> holders = Holders();
            foreach (ContentSnapshot.DirectoryInfo directory in m_Snapshot.directories)
            {
                string key = "dir/" + directory.buildName;
                var roots = Objects(key + "/roots", directory.roots, o => null, false);
                var loaded = Objects(key + "/loaded", directory.loaded, o => holders.TryGetValue(o.id, out string by) ? "held by " + by : null, true);
                if (!string.IsNullOrEmpty(m_Search.value) && roots.Count == 0 && loaded.Count == 0)
                {
                    continue;
                }

                var children = new List<TreeViewItemData<Row>>
                {
                    Group(key + "/roots", "Roots", directory.roots.Count.ToString(), "Root assets: loaded while the directory is registered.", roots),
                    Group(key + "/loaded", "Loaded", directory.loadedKnown ? directory.loaded.Count.ToString() : "?", directory.loadedKnown ? "Other objects loaded from this directory right now." : "Unity's loading data for this directory wasn't found, so only its roots are shown.", loaded),
                };
                int notHeld = directory.loaded.Count(o => o.indexed && !holders.ContainsKey(o.id));
                var row = new Row
                {
                    Title = directory.buildName,
                    Detail = $"{directory.source} · {directory.path}",
                    Badge = directory.loadedKnown ? $"{directory.roots.Count} roots · {directory.loaded.Count} loaded" : $"{directory.roots.Count} roots",
                    Tooltip = $"{directory.path}\nBuilt for {directory.buildTarget} with Unity {directory.unityVersion}, {directory.builtAt}" + (notHeld > 0 ? $"\n{notHeld} {Plural(notHeld, "object")} loaded by key and held by no loader." : string.Empty),
                    Icon = EditorGUIUtility.IconContent("Folder Icon").image,
                    Warning = notHeld > 0,
                };
                items.Add(new TreeViewItemData<Row>(Id(key), row, children));
            }
        }

        private void AddLoaders(List<TreeViewItemData<Row>> items)
        {
            foreach (ContentSnapshot.LoaderInfo loader in m_Snapshot.loaders.Where(l => l.loaded.Count > 0 || string.IsNullOrEmpty(m_Search.value)))
            {
                string key = "loader/" + loader.name + "/" + loader.createdBy + "/" + items.Count;
                var children = Objects(key, loader.loaded, o => string.IsNullOrEmpty(o.directory) ? null : o.directory, false);
                if (!string.IsNullOrEmpty(m_Search.value) && children.Count == 0)
                {
                    continue;
                }

                var row = new Row
                {
                    Title = loader.name,
                    Detail = loader.createdBy != null ? "created in " + loader.createdBy : null,
                    Badge = $"{loader.loaded.Count} loaded",
                    Tooltip = loader.createdBy != null ? $"{loader.name}, created in {loader.createdBy}." : loader.name,
                    Icon = EditorGUIUtility.IconContent("cs Script Icon").image,
                };
                items.Add(new TreeViewItemData<Row>(Id(key), row, children));
            }

            Dictionary<ulong, string> holders = Holders();
            List<ContentSnapshot.ObjectInfo> unheld = m_Snapshot.directories.SelectMany(d => d.loaded).Where(o => !holders.ContainsKey(o.id)).ToList();
            List<ContentSnapshot.ObjectInfo> leaked = unheld.Where(o => o.indexed).ToList();
            var orphans = Objects("orphans", leaked, o => o.directory, false);
            if (orphans.Count > 0)
            {
                var row = new Row
                {
                    Title = "Held by No Loader",
                    Badge = $"{leaked.Count} loaded",
                    Tooltip = "Loaded by key, but no live loader holds them: a loader was collected without Dispose, or code loaded them with Loadable directly and didn't release them.",
                    Icon = EditorGUIUtility.IconContent("console.warnicon.sml").image,
                    Group = true,
                };
                items.Add(new TreeViewItemData<Row>(Id("orphans"), row, orphans));
            }

            List<ContentSnapshot.ObjectInfo> dependencies = unheld.Where(o => !o.indexed).ToList();
            var dependencyRows = Objects("dependencies", dependencies, o => o.directory, false);
            if (dependencyRows.Count > 0)
            {
                var row = new Row
                {
                    Title = "Dependencies",
                    Badge = $"{dependencies.Count} loaded",
                    Tooltip = "Loaded because loaded content references them; they go when what references them is released.",
                    Group = true,
                };
                items.Add(new TreeViewItemData<Row>(Id("dependencies"), row, dependencyRows));
            }
        }

        // Which loaders hold each object, by instance id.
        private Dictionary<ulong, string> Holders()
        {
            var holders = new Dictionary<ulong, string>();
            foreach (ContentSnapshot.LoaderInfo loader in m_Snapshot.loaders)
            {
                foreach (ContentSnapshot.ObjectInfo obj in loader.loaded)
                {
                    holders[obj.id] = holders.TryGetValue(obj.id, out string others) ? others + ", " + loader.name : loader.name;
                }
            }

            return holders;
        }

        private List<TreeViewItemData<Row>> Objects(string key, IEnumerable<ContentSnapshot.ObjectInfo> objects, Func<ContentSnapshot.ObjectInfo, string> detail, bool unheldWhenNoDetail)
        {
            string search = m_Search.value;
            var rows = new List<TreeViewItemData<Row>>();
            foreach (ContentSnapshot.ObjectInfo obj in objects.OrderBy(o => o.name, StringComparer.OrdinalIgnoreCase))
            {
                string typeName = obj.type?.Substring(obj.type.LastIndexOf('.') + 1);
                if (!string.IsNullOrEmpty(search) && obj.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 && (typeName ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                string text = detail(obj);
                bool unheld = unheldWhenNoDetail && text == null;
                bool warning = unheld && obj.indexed;
                var row = new Row
                {
                    Title = obj.name,
                    Detail = warning ? "held by no loader" : unheld ? "dependency" : text,
                    Badge = typeName,
                    Tooltip = $"{obj.name} ({obj.type})"
                        + (warning ? "\nLoaded by key, but no live loader holds it: a loader was collected without Dispose, or code loaded it with Loadable directly and didn't release it. (Or other loaded content references it.)"
                            : unheld ? "\nLoaded because loaded content references it." : string.Empty)
                        + (m_Target == k_PlayMode ? "\nClick to select it." : string.Empty),
                    Icon = Icon(obj),
                    Warning = warning,
                    Id = obj.id,
                };
                rows.Add(new TreeViewItemData<Row>(Id(key + "/" + obj.id), row));
            }

            return rows;
        }

        private static TreeViewItemData<Row> Group(string key, string title, string badge, string tooltip, List<TreeViewItemData<Row>> children)
        {
            return new TreeViewItemData<Row>(Id(key), new Row { Title = title, Badge = badge, Tooltip = tooltip, Group = true }, children);
        }

        private static int Id(string key)
        {
            // Stable between snapshots, so expanded rows stay expanded as the content changes.
            unchecked
            {
                int hash = 23;
                foreach (char c in key)
                {
                    hash = hash * 31 + c;
                }

                return hash;
            }
        }

        private Texture Icon(ContentSnapshot.ObjectInfo obj)
        {
            string key = obj.type + ", " + obj.assembly;
            if (!m_Icons.TryGetValue(key, out Texture icon))
            {
                Type type = Type.GetType(key);
                icon = type != null ? AssetPreview.GetMiniTypeThumbnail(type) : null;
                m_Icons[key] = icon != null ? icon : EditorGUIUtility.IconContent("ScriptableObject Icon").image;
                icon = m_Icons[key];
            }

            return icon;
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ct-loaded__row");
            row.Add(new Image().WithClass("ct-loaded__icon"));
            row.Add(new Label().WithClass("ct-loaded__title"));
            row.Add(new Image { image = EditorGUIUtility.IconContent("console.warnicon.sml").image }.WithClass("ct-loaded__warning"));
            row.Add(new Label().WithClass("ct-loaded__detail"));
            row.Add(new Label().WithClass("ct-loaded__badge"));
            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            Row row = m_Tree.GetItemDataForIndex<Row>(index);
            var icon = element.Q<Image>(className: "ct-loaded__icon");
            icon.image = row.Icon;
            icon.style.display = row.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            element.Q<Label>(className: "ct-loaded__title").text = row.Title;
            element.Q<Label>(className: "ct-loaded__detail").text = row.Detail;
            element.Q<Label>(className: "ct-loaded__badge").text = row.Badge;
            element.Q(className: "ct-loaded__warning").style.display = row.Warning ? DisplayStyle.Flex : DisplayStyle.None;
            element.EnableInClassList("ct-loaded__row--group", row.Group);
            element.tooltip = row.Tooltip;
        }

        private void OnSelected(IEnumerable<object> selection)
        {
            if (m_Target != k_PlayMode || !(selection.FirstOrDefault() is Row row) || row.Id == 0)
            {
                return;
            }

            UnityEngine.Object obj = EditorUtility.EntityIdToObject(EntityId.FromULong(row.Id));
            if (obj != null)
            {
                Selection.activeObject = obj;
                EditorGUIUtility.PingObject(obj);
            }
        }

        private static string Plural(int count, string one, string many = null)
        {
            return count == 1 ? one : many ?? one + "s";
        }
    }
}
