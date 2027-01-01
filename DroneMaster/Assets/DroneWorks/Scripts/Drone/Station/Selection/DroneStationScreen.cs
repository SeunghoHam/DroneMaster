using System;
using System.Collections.Generic;
using DroneMaster.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Entry = DroneMaster.Station.DroneStationFeeds.Entry;

namespace DroneMaster.Station
{
    // Follow TestPlayer's Update, then publish the summary before StationTopBar.LateUpdate.
    [DefaultExecutionOrder(-20)]
    public sealed class DroneStationScreen : MonoBehaviour
    {
        [SerializeField] private GameObject body;
        [SerializeField] private RectTransform grid;
        [SerializeField] private DroneStationItem tileTemplate;
        [SerializeField] private DroneStationItem cardTemplate;
        [SerializeField] private ScrollRect roster;
        [SerializeField] private Button previousCards;
        [SerializeField] private Button nextCards;
        [SerializeField] private Button previousFeed;
        [SerializeField] private Button nextFeed;
        [SerializeField] private GameObject emptyRoster;
        [SerializeField, Min(0)] private int initialFavorites = 4;
        [SerializeField, Min(0)] private float cardGap = 14;

        public int SelectedNumber { get; private set; }
        public event Action<int, DroneStationSource> DroneSelected;

        private const int PageSize = 16;
        private readonly List<DroneStationItem> cards = new();
        private readonly List<DroneStationItem> tiles = new();
        private readonly List<Entry> favorites = new();
        private readonly HashSet<int> starred = new();
        private readonly Entry[] visibleFeeds = new Entry[PageSize];
        private UIManager manager;
        private StationTopBar topBar;
        private DroneStationFeeds feeds;
        internal FieldStation Field { get; set; }
        private DroneStationItem hovered;
        private int previewNumber;
        private int displayedFocus = -1;
        private int side;
        private int page;
        private bool initialized;
        private bool demo;
        private float cardStep;
        private float? scrollTarget;
        private float lastScroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/DroneWorks.unity") return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent(out UIManager ui)) continue;
                Attach(ui);
                break;
            }
        }

        internal static DroneStationScreen Attach(UIManager ui, DroneTabletView tablet = null)
        {
            var prefab = Resources.Load<GameObject>("DroneStationScreen");
            var instance = Instantiate(prefab, ui.DroneContent, false).GetComponent<DroneStationScreen>();
            instance.Initialize(ui, tablet);
            return instance;
        }

        private void Initialize(UIManager ui, DroneTabletView tablet)
        {
            manager = ui;
            topBar = ui.GetComponentInChildren<StationTopBar>(true);

            // DroneContent already reserves the header space. Fill it without a second inset.
            var root = (RectTransform)transform;
            root.localScale = Vector3.one;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var bodyRect = (RectTransform)body.transform;
            bodyRect.offsetMin = bodyRect.offsetMax = Vector2.zero;
            GetComponent<CanvasScaler>().enabled = false;
            // Keep the prefab's serialized contract. Only the field tablet owns the new view.
            body.SetActive(tablet == null);
            if (tablet != null)
            {
                var rail = roster.content.GetComponentInParent<ScrollRect>(true).transform.parent;
                tablet.SetProductionIcon(rail.Find("Drone").GetComponent<Image>().sprite);
                return;
            }
            feeds = new DroneStationFeeds(transform);
            cardStep = ((RectTransform)cardTemplate.transform).sizeDelta.x + cardGap;
            previousCards.onClick.AddListener(() => ScrollCards(-1));
            nextCards.onClick.AddListener(() => ScrollCards(1));
            previousFeed.onClick.AddListener(() => Cycle(-1));
            nextFeed.onClick.AddListener(() => Cycle(1));
            manager.DroneModeChanged += SetDroneMode;
            if (manager.IsDroneActive) SetDroneMode(true);
        }

        private void SetDroneMode(bool active)
        {
            if (!active)
            {
                hovered = null;
                previewNumber = 0;
                scrollTarget = null;
                roster.StopMovement();
                feeds.Hide();
                return;
            }

            // One wheel notch down reveals the next drone in the horizontal list.
            if (EventSystem.current && EventSystem.current.currentInputModule is InputSystemUIInputModule input
                && input.scrollDeltaPerTick > 0)
                roster.scrollSensitivity = -cardStep / input.scrollDeltaPerTick;
        }

        private void LateUpdate()
        {
            if (Field != null) { Field.Draw(); return; }
            if (feeds == null) return;
            if (feeds.Refresh()) RefreshRoster();
            int focus = previewNumber > 0 ? previewNumber : SelectedNumber;
            float left = UpdateScroll();
            UpdateCards(left, focus);
            if (displayedFocus != focus) AssignTiles(focus);
            UpdateVideos(focus);
        }

        private void OnDestroy()
        {
            if (manager) manager.DroneModeChanged -= SetDroneMode;
            feeds?.Dispose();
        }

        private DroneStationItem CreateItem(DroneStationItem template, Transform parent, string itemName)
        {
            DroneStationItem item = Instantiate(template, parent, false);
            item.name = itemName;
            item.Bind(this);
            item.gameObject.SetActive(true);
            return item;
        }

        private void RefreshRoster()
        {
            hovered = null;
            previewNumber = 0;
            bool reset = !initialized || demo != feeds.IsDemo;
            if (reset)
            {
                demo = feeds.IsDemo;
                initialized = feeds.Entries.Count > 0;
                starred.Clear();
                for (int i = 0; i < Mathf.Min(initialFavorites, feeds.Entries.Count); i++)
                    starred.Add(feeds.Entries[i].Number);
                SelectedNumber = 0;
                page = 0;
            }
            if (feeds.Find(SelectedNumber) == null) SelectedNumber = 0;

            int count = feeds.Entries.Count;
            emptyRoster.SetActive(count == 0);
            while (cards.Count < count)
                cards.Add(CreateItem(cardTemplate, roster.content, $"Card{cards.Count + 1:00}"));

            int slots = count;
            float total = Mathf.Max(0, slots * cardStep - cardGap);
            float viewportWidth = roster.viewport.rect.width;
            float margin = Mathf.Max(0, (viewportWidth - total) * .5f);
            roster.content.sizeDelta = new Vector2(Mathf.Max(viewportWidth, total), 0);
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                int number = feeds.Entries[i].Number;
                cards[i].SetState(number, starred.Contains(number), number == SelectedNumber);
                ((RectTransform)cards[i].transform).anchoredPosition = new Vector2(margin + i * cardStep, 0);
            }
            scrollTarget = null;
            roster.StopMovement();
            float maxScroll = Mathf.Max(0, total - viewportWidth);
            float left = reset ? 0 : Mathf.Clamp(-roster.content.anchoredPosition.x, 0, maxScroll);
            roster.content.anchoredPosition = new Vector2(-left, 0);
            RebuildGrid();
        }

        private void RebuildGrid()
        {
            favorites.Clear();
            foreach (Entry entry in feeds.Entries)
                if (starred.Contains(entry.Number)) favorites.Add(entry);

            page = Mathf.Min(page, Mathf.Max(0, (favorites.Count - 1) / PageSize));
            side = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(favorites.Count)), 2, 4);
            previousFeed.interactable = nextFeed.interactable = favorites.Count > 1;
            while (tiles.Count < side * side)
                tiles.Add(CreateItem(tileTemplate, grid, $"Feed{tiles.Count + 1:00}"));

            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].gameObject.SetActive(i < side * side);
                if (i >= side * side) continue;
                tiles[i].SetTileLayout(side, demo);
                var rect = (RectTransform)tiles[i].transform;
                int x = i % side, y = side - 1 - i / side;
                rect.anchorMin = new Vector2(x, y) / side;
                rect.anchorMax = new Vector2(x + 1, y + 1) / side;
                rect.offsetMin = Vector2.one * 2;
                rect.offsetMax = -Vector2.one * 2;
            }
            displayedFocus = -1;
            if (topBar) topBar.SetSelection(favorites.Count, side, side);
        }

        private void UpdateCards(float left, int focus)
        {
            Transform origin = manager.RadarOrigin;
            Vector3 center = origin ? origin.position : Vector3.zero;
            // Keep one adjacent card ready for the ScrollRect's inertial movement.
            int first = Mathf.Max(0, Mathf.FloorToInt(left / cardStep) - 1);
            int end = Mathf.Min(feeds.Entries.Count, Mathf.CeilToInt((left + roster.viewport.rect.width) / cardStep) + 1);
            for (int i = first; i < end; i++)
            {
                Entry entry = feeds.Entries[i];
                cards[i].SetState(entry.Number, starred.Contains(entry.Number), entry.Number == focus);
                cards[i].SetDistance(origin ? Mathf.RoundToInt(Vector3.Distance(center, entry.Position)) : -1);
            }
        }

        private float UpdateScroll()
        {
            float left = -roster.content.anchoredPosition.x;
            if (scrollTarget.HasValue)
            {
                // Wheel and drag input take over immediately from an arrow tap.
                // RectTransform can round a fraction of a pixel when rebuilding the viewport.
                if (Mathf.Abs(left - lastScroll) > .25f) scrollTarget = null;
                else
                {
                    float target = scrollTarget.Value;
                    left = Mathf.Lerp(left, target, 1 - Mathf.Exp(-24 * Time.unscaledDeltaTime));
                    if (Mathf.Abs(target - left) < .5f)
                    {
                        left = target;
                        scrollTarget = null;
                    }
                    roster.content.anchoredPosition = new Vector2(-left, 0);
                    lastScroll = left;
                }
            }
            previousCards.interactable = left > .5f;
            nextCards.interactable = left < roster.content.rect.width - roster.viewport.rect.width - .5f;
            return left;
        }

        private void AssignTiles(int focus)
        {
            displayedFocus = focus;
            Entry preview = feeds.Find(focus);
            int first = page * PageSize;
            if (preview != null && starred.Contains(focus))
                first = favorites.IndexOf(preview) / PageSize * PageSize;

            int visible = Mathf.Min(side * side, favorites.Count - first);
            // A non-favorite borrows the first free tile, or the last tile of a full grid.
            int borrowed = preview != null && !starred.Contains(focus) ? Mathf.Min(visible, side * side - 1) : -1;
            for (int i = 0; i < side * side; i++)
            {
                Entry entry = i == borrowed ? preview : i < visible ? favorites[first + i] : null;
                visibleFeeds[i] = entry;
                tiles[i].SetState(entry?.Number ?? 0, entry != null && i != borrowed, entry != null && entry.Number == focus);
            }
        }

        private void UpdateVideos(int focus)
        {
            float width = grid.rect.width / side - 8;
            float aspect = width / Mathf.Max(1, grid.rect.height / side - 8);
            int pixels = Mathf.CeilToInt(width * (manager.IsFieldTablet ? grid.lossyScale.x : 1f));
            manager.BeginDroneFrame();
            feeds.BeginFrame();
            for (int i = 0; i < side * side; i++)
            {
                Entry entry = visibleFeeds[i];
                if (entry == null) continue;
                Texture texture = entry.Source ? entry.Source.Texture : null;
                if (texture) manager.UseDroneFeed(texture);
                else texture = feeds.ShowPreview(entry, aspect, pixels, entry.Number == focus);
                tiles[i].Display(texture, aspect);
            }
            feeds.EndFrame();
        }

        internal void Preview(DroneStationItem item, int number)
        {
            hovered = item;
            previewNumber = number;
        }

        internal void EndPreview(DroneStationItem item)
        {
            if (hovered != item) return;
            hovered = null;
            previewNumber = 0;
        }

        internal void ToggleFavorite(int number)
        {
            if (Field != null) { Field.Star(number); return; }
            if (number <= 0 || manager.TabletModalOpen) return;
            if (!starred.Add(number))
            {
                starred.Remove(number);
                if (SelectedNumber == number) SelectedNumber = 0;
            }
            if (hovered && hovered.transform.parent == grid) EndPreview(hovered);
            RebuildGrid();
        }

        // Slots follow the sorted favorites, independent of the current page and hover preview.
        internal DroneStationSource FavoriteAt(int slot)
        {
            if (Field != null) return Field.Favorite(slot);
            if (feeds.Refresh()) RefreshRoster();
            return slot >= 1 && slot <= favorites.Count ? favorites[slot - 1].Source : null;
        }

        internal void RegisterDeployment(int number)
        {
            if (Field != null) return; // Field inventory commits only after control succeeds.
            // Keep the first few launches visible without replacing the player's existing stars.
            if (feeds.Entries.Count < initialFavorites) starred.Add(number);
            if (feeds.Refresh()) RefreshRoster();
            SelectDrone(number);
            var entry = feeds.Find(number);
            if (entry != null) MoveCards(entry.RosterIndex * cardStep);
        }

        internal void SelectDrone(int number)
        {
            if (Field != null) { Field.Select(number); return; }
            Entry entry = feeds.Find(number);
            if (entry == null) return;
            SelectedNumber = number;
            if (starred.Contains(number)) page = favorites.IndexOf(entry) / PageSize;
            displayedFocus = -1;
            DroneSelected?.Invoke(number, entry.Source);
        }

        internal void PublishFieldSelection(DroneStationSource source)
        {
            SelectedNumber = source ? source.Number : 0;
            DroneSelected?.Invoke(SelectedNumber, source);
        }

        private void Cycle(int direction)
        {
            if (favorites.Count < 2) return;
            int index = favorites.IndexOf(feeds.Find(SelectedNumber));
            if (index < 0 && direction < 0) index = 0;
            Entry entry = favorites[(index + direction + favorites.Count) % favorites.Count];
            SelectDrone(entry.Number);
            int card = entry.RosterIndex;
            float scroll = -roster.content.anchoredPosition.x;
            float right = card * cardStep + cardStep - cardGap - roster.viewport.rect.width;
            MoveCards(Mathf.Clamp(scroll, right, card * cardStep));
        }

        private void ScrollCards(int direction)
        {
            float index = (scrollTarget ?? -roster.content.anchoredPosition.x) / cardStep;
            MoveCards((Mathf.Round(index) + direction) * cardStep);
        }

        private void MoveCards(float offset)
        {
            roster.StopMovement();
            float max = Mathf.Max(0, roster.content.rect.width - roster.viewport.rect.width);
            lastScroll = -roster.content.anchoredPosition.x;
            scrollTarget = Mathf.Clamp(offset, 0, max);
        }
    }
}
