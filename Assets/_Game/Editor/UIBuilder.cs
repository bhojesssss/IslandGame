using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>Builds the uGUI canvases: in-game HUD + panels, and the main menu.</summary>
static class UIBuilder
{
    static readonly Color HudColor = new(0.05f, 0.06f, 0.08f, 0.72f);
    static readonly Color Gold = new(1f, 0.85f, 0.4f);
    static readonly Color Muted = new(0.75f, 0.75f, 0.78f);
    static readonly Color ButtonColor = new(0.2f, 0.33f, 0.45f);

    static Sprite roundedSprite;

    static Sprite Rounded => roundedSprite != null
        ? roundedSprite
        : roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

    // ===================================================================== Basic helpers

    static RectTransform Rect(GameObject parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(GameObject parent, string name, Vector2 offsetMin = default, Vector2 offsetMax = default)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    static UnityEngine.UI.Image Image(GameObject go, Color color, Sprite sprite = null, bool raycast = false)
    {
        var image = go.AddComponent<UnityEngine.UI.Image>();
        image.color = color;
        image.raycastTarget = raycast;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
        }
        return image;
    }

    static UnityEngine.UI.Image Icon(GameObject parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, float size)
    {
        var rt = Rect(parent, name, anchor, new Vector2(0f, 0.5f), position, new Vector2(size, size));
        var image = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI Text(RectTransform rt, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal)
    {
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    /// <summary>Text in the pixel font. Sizes that are multiples of 10 put every font pixel on whole canvas units.</summary>
    static TextMeshProUGUI PixelText(RectTransform rt, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var tmp = Text(rt, text, size, color, align);
        tmp.font = MenuArt.Font;
        return tmp;
    }

    static UnityEngine.UI.Button Button(GameObject parent, string name, string label, Vector2 anchor, Vector2 position,
        Vector2 size, UnityAction onClick, float fontSize = 30f)
    {
        var rt = Rect(parent, name, anchor, new Vector2(0.5f, 0.5f), position, size);
        var image = Image(rt.gameObject, Color.white, MenuArt.Load("UiButton"), true);
        var button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = new Color(0.32f, 0.5f, 0.66f);
        colors.selectedColor = new Color(0.36f, 0.56f, 0.72f);
        colors.pressedColor = new Color(0.16f, 0.25f, 0.34f);
        colors.disabledColor = new Color(0.25f, 0.25f, 0.27f, 0.8f);
        button.colors = colors;

        // The button face is a little higher than its box because of the thick bottom edge.
        var labelRt = Stretch(rt.gameObject, "Label", new Vector2(8f, 8f), new Vector2(-8f, 0f));
        PixelText(labelRt, label, fontSize, Color.white).textWrappingMode = TextWrappingModes.NoWrap;
        if (onClick != null) UnityEventTools.AddPersistentListener(button.onClick, onClick);
        return button;
    }

    static GameObject Canvas(string name, int sortingOrder = 0)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var canvas = go.AddComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        return go;
    }

    public static void EventSystem()
    {
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        var module = go.AddComponent<InputSystemUIInputModule>();

        // Use the "UI" map of the project's input actions asset.
        const string assetPath = "Assets/InputSystem_Actions.inputactions";
        var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(assetPath);
        if (asset == null)
        {
            Debug.LogWarning("[Builder] InputSystem_Actions.inputactions not found; UI input module uses its defaults.");
            return;
        }
        // The importer stores one InputActionReference sub-asset per action; use those so the scene keeps valid links.
        var references = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<UnityEngine.InputSystem.InputActionReference>().ToArray();
        UnityEngine.InputSystem.InputActionReference Ref(string action) =>
            references.FirstOrDefault(r => r.action != null && r.action.actionMap.name == "UI" && r.action.name == action);
        module.actionsAsset = asset;
        module.point = Ref("Point");
        module.leftClick = Ref("Click");
        module.rightClick = Ref("RightClick");
        module.middleClick = Ref("MiddleClick");
        module.scrollWheel = Ref("ScrollWheel");
        module.move = Ref("Navigate");
        module.submit = Ref("Submit");
        module.cancel = Ref("Cancel");
        module.trackedDevicePosition = Ref("TrackedDevicePosition");
        module.trackedDeviceOrientation = Ref("TrackedDeviceOrientation");
    }

    /// <summary>Full-screen dim overlay with a centered window. Returns (overlay, window).</summary>
    static (GameObject overlay, GameObject window) Panel(GameObject canvas, string name, Vector2 windowSize)
    {
        var overlay = Stretch(canvas, name).gameObject;
        Image(overlay, new Color(0f, 0f, 0f, 0.78f), null, true);
        var window = Rect(overlay, "Window", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, windowSize);
        Image(window.gameObject, Color.white, MenuArt.Load("UiPanel"), true);
        return (overlay, window.gameObject);
    }

    static TextMeshProUGUI Title(GameObject window, string text, float y, Color color, float size = 50f)
    {
        var rt = Rect(window, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y),
            new Vector2(((RectTransform)window.transform).sizeDelta.x - 60f, 70f));
        var title = PixelText(rt, text, size, color);
        title.enableAutoSizing = true; // long clue titles shrink to one line
        title.fontSizeMin = 24f;
        title.fontSizeMax = size;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        return title;
    }

    // ===================================================================== Settings window (main menu and pause menu)

    static SettingsPanel BuildSettingsPanel(GameObject canvas)
    {
        var (overlay, window) = Panel(canvas, "SettingsPanel", new Vector2(980f, 660f));
        var settings = overlay.AddComponent<SettingsPanel>();
        Title(window, "Pengaturan", -36f, Gold, 60f);

        var group = Rect(window, "Volumes", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(860f, 270f));
        var canvasGroup = group.gameObject.AddComponent<CanvasGroup>();
        var topLeft = new Vector2(0f, 1f);
        (UnityEngine.UI.Slider slider, TextMeshProUGUI value) Row(string name, string label, int index)
        {
            float y = -index * 90f;
            PixelText(Rect(group.gameObject, name + "Label", topLeft, topLeft, new Vector2(0f, y), new Vector2(280f, 80f)),
                label, 30f, Color.white, TextAlignmentOptions.Left);
            var slider = Slider(group.gameObject, name + "Slider", topLeft, new Vector2(490f, y - 40f), new Vector2(400f, 48f));
            var value = PixelText(Rect(group.gameObject, name + "Value", topLeft, topLeft, new Vector2(730f, y), new Vector2(130f, 80f)),
                "100%", 30f, Gold, TextAlignmentOptions.Right);
            return (slider, value);
        }
        var master = Row("Master", "Utama", 0);
        var music = Row("Music", "Musik", 1);
        var sfx = Row("Sfx", "Efek Suara", 2);

        // Mute: a checkbox; the whole row can be clicked.
        var mute = Rect(window, "MuteToggle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(860f, 72f));
        Image(mute.gameObject, Color.clear, null, true);
        var box = Rect(mute.gameObject, "Box", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
        var boxImage = Image(box.gameObject, Color.white, MenuArt.Load("UiSlot"));
        var check = Rect(box.gameObject, "Check", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));
        var checkImage = Image(check.gameObject, Color.white);
        checkImage.sprite = MenuArt.Load("UiCheck");
        PixelText(Rect(mute.gameObject, "Label", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(760f, 72f)),
            "Bisukan semua suara", 30f, Color.white, TextAlignmentOptions.Left);
        var toggle = mute.gameObject.AddComponent<UnityEngine.UI.Toggle>();
        toggle.targetGraphic = boxImage;
        toggle.graphic = checkImage;
        toggle.colors = HighlightColors(toggle.colors);

        Button(window, "BackButton", "Kembali", new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(320f, 76f), settings.Close);

        BuilderUtil.Set(settings, "masterSlider", master.slider);
        BuilderUtil.Set(settings, "musicSlider", music.slider);
        BuilderUtil.Set(settings, "sfxSlider", sfx.slider);
        BuilderUtil.Set(settings, "masterValue", master.value);
        BuilderUtil.Set(settings, "musicValue", music.value);
        BuilderUtil.Set(settings, "sfxValue", sfx.value);
        BuilderUtil.Set(settings, "muteToggle", toggle);
        BuilderUtil.Set(settings, "sliderGroup", canvasGroup);
        overlay.SetActive(false);
        return settings;
    }

    /// <summary>Colours for controls drawn in full colour: slightly dim until the mouse or keyboard is on them.</summary>
    static UnityEngine.UI.ColorBlock HighlightColors(UnityEngine.UI.ColorBlock colors)
    {
        colors.normalColor = new Color(0.78f, 0.78f, 0.78f);
        colors.highlightedColor = colors.selectedColor = colors.pressedColor = Color.white;
        return colors;
    }

    /// <summary>Volume slider with ten steps, so one key press changes it by 10%.</summary>
    static UnityEngine.UI.Slider Slider(GameObject parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rt = Rect(parent, name, anchor, new Vector2(0.5f, 0.5f), position, size);
        Image(rt.gameObject, Color.clear, null, true); // makes the whole height clickable
        var track = Stretch(rt.gameObject, "Track", new Vector2(0f, 6f), new Vector2(0f, -6f));
        Image(track.gameObject, Color.white, MenuArt.Load("UiSlot"));
        var fillArea = Stretch(rt.gameObject, "FillArea", new Vector2(12f, 18f), new Vector2(-12f, -18f));
        var fill = Stretch(fillArea.gameObject, "Fill");
        Image(fill.gameObject, Color.white, MenuArt.Load("UiFill"));
        var handleArea = Stretch(rt.gameObject, "HandleArea", new Vector2(16f, 0f), new Vector2(-16f, 0f));
        var handle = Stretch(handleArea.gameObject, "Handle");
        handle.sizeDelta = new Vector2(32f, 0f);
        var handleImage = Image(handle.gameObject, Color.white);
        handleImage.sprite = MenuArt.Load("UiKnob");

        var slider = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.colors = HighlightColors(slider.colors);
        slider.wholeNumbers = true;
        slider.maxValue = 10f;
        slider.value = 10f;
        return slider;
    }

    // ===================================================================== In-game UI

    public static GameUI BuildGameUI(AssetsBuilder.Art art, Texture2D minimapTexture, Vector2 worldSize)
    {
        var canvas = Canvas("GameCanvas");
        var ui = canvas.AddComponent<GameUI>();

        // ---------- Status panel (top-left) ----------
        // Bars, pips and crystal segments come from the UI sheet Assets/06.png (sprite numbers 06_N below),
        // drawn at a whole-pixel scale so the pixel art stays crisp.
        var status = Rect(canvas, "StatusPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(470f, 282f));
        Image(status.gameObject, HudColor, Rounded);
        var topLeft = new Vector2(0f, 1f);
        var middleLeft = new Vector2(0f, 0.5f);

        UnityEngine.UI.Image Sheet(GameObject parent, string name, Sprite sprite, Vector2 position, float pixelScale, Vector2 pivot)
        {
            var rt = Rect(parent, name, topLeft, pivot, position, sprite.rect.size * pixelScale);
            var image = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // Slanted bar: empty frame with the full bar on top, cut horizontally by fillAmount (44x9 sprite at 8x).
        (UnityEngine.UI.Image fill, TextMeshProUGUI text) Bar(string label, float y, Color color, int fullSprite, int emptySprite)
        {
            var labelRt = Rect(status.gameObject, label + "Label", topLeft, topLeft, new Vector2(16f, y), new Vector2(60f, 72f));
            Text(labelRt, label, 26, color, TextAlignmentOptions.Left, FontStyles.Bold);
            var frame = Sheet(status.gameObject, label + "Bar", art.Bar(emptySprite), new Vector2(76f, y), 8f, topLeft);
            var fillRt = Stretch(frame.gameObject, "Fill");
            var fill = fillRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            fill.sprite = art.Bar(fullSprite);
            fill.raycastTarget = false;
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            var text = Text(Stretch(frame.gameObject, "Value"), "100 / 100", 22, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            text.outlineWidth = 0.25f;
            return (fill, text);
        }
        var hp = Bar("HP", -12f, new Color(1f, 0.55f, 0.42f), 21, 25); // red-orange bar
        var mp = Bar("MP", -92f, new Color(0.45f, 0.85f, 1f), 6, 10);  // cyan bar

        // Gold: coin + number.
        Icon(status.gameObject, "GoldIcon", art.Coin, topLeft, new Vector2(16f, -190f), 40f);
        var goldText = Text(Rect(status.gameObject, "GoldText", topLeft, middleLeft, new Vector2(60f, -190f), new Vector2(100f, 36f)),
            "0", 26, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);

        // Crystals: three silver segments (06_105-107 empty, 06_108-110 found) + count.
        Icon(status.gameObject, "CrystalIcon", art.Crystal, topLeft, new Vector2(180f, -190f), 40f);
        var crystalEmpty = new[] { art.Bar(105), art.Bar(106), art.Bar(107) };
        var crystalFull = new[] { art.Bar(108), art.Bar(109), art.Bar(110) };
        var crystalSegments = new UnityEngine.UI.Image[3];
        float segmentX = 226f;
        for (int i = 0; i < 3; i++)
        {
            crystalSegments[i] = Sheet(status.gameObject, "CrystalSegment" + i, crystalEmpty[i], new Vector2(segmentX, -190f), 3f, middleLeft);
            segmentX += crystalEmpty[i].rect.width * 3f;
        }
        var crystalText = Text(Rect(status.gameObject, "CrystalText", topLeft, middleLeft, new Vector2(segmentX + 10f, -190f), new Vector2(80f, 36f)),
            "0 / 3", 22, Muted, TextAlignmentOptions.Left, FontStyles.Bold);

        // Potions (max 5 each): five-pip bar, 06_0 = five pips ... 06_5 = none.
        var pipSprites = Enumerable.Range(0, 6).Select(count => art.Bar(5 - count)).ToArray();
        UnityEngine.UI.Image PotionPips(string name, Sprite icon, float x, string key)
        {
            Icon(status.gameObject, name + "Icon", icon, topLeft, new Vector2(x, -240f), 40f);
            var pips = Sheet(status.gameObject, name + "Pips", pipSprites[0], new Vector2(x + 44f, -240f), 3f, middleLeft);
            var keyRt = Rect(status.gameObject, name + "Key", topLeft, middleLeft, new Vector2(x + 146f, -240f), new Vector2(44f, 30f));
            Text(keyRt, key, 18, Muted, TextAlignmentOptions.Left);
            return pips;
        }
        var healthPotionPips = PotionPips("HealthPotion", art.HealthPotion, 16f, "[1]");
        var manaPotionPips = PotionPips("ManaPotion", art.ManaPotion, 240f, "[2]");

        // ---------- Objective, toast, prompt, controls ----------
        var objective = Rect(canvas, "Objective", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 48f));
        Image(objective.gameObject, HudColor, Rounded);
        var objectiveText = Text(Stretch(objective.gameObject, "Text", new Vector2(16f, 0f), new Vector2(-16f, 0f)), "", 24, Gold);

        var toast = Rect(canvas, "Toast", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(1160f, 64f));
        Image(toast.gameObject, new Color(0.05f, 0.06f, 0.08f, 0.85f), Rounded);
        var toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;
        var toastText = Text(Stretch(toast.gameObject, "Text", new Vector2(20f, 4f), new Vector2(-20f, -4f)), "", 26, Color.white);

        var prompt = Rect(canvas, "Prompt", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(520f, 62f));
        Image(prompt.gameObject, new Color(0.05f, 0.06f, 0.08f, 0.85f), Rounded);
        var promptText = Text(Stretch(prompt.gameObject, "Text"), "[E] Buka", 30, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        var controls = Rect(canvas, "ControlsHint", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(1500f, 34f));
        Text(controls, "WASD: Gerak    Klik Kiri / J: Pedang    Klik Kanan / K: Panah (15 MP)    E: Interaksi    1 / 2: Potion    I: Inventory    M: Peta    Esc: Jeda",
            19, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Left);

        BuildMinimap(canvas, art, minimapTexture, worldSize);

        // ---------- Clue panel ----------
        var (clueOverlay, clueWindow) = Panel(canvas, "CluePanel", new Vector2(980f, 620f));
        var clueTitle = Title(clueWindow, "Petunjuk", -28f, Gold);
        var clueBodyRt = Rect(clueWindow, "Body", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(880f, 420f));
        var clueBody = Text(clueBodyRt, "", 27, new Color(0.93f, 0.9f, 0.84f), TextAlignmentOptions.TopLeft);
        var clueFooter = Rect(clueWindow, "Footer", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(880f, 40f));
        Text(clueFooter, "<color=#FFD966>[E]</color> Tutup", 24, Muted);

        // ---------- Upgrade panel ----------
        var (upgradeOverlay, upgradeWindow) = Panel(canvas, "UpgradePanel", new Vector2(1000f, 720f));
        Title(upgradeWindow, "Kuil Peningkatan", -24f, Gold);
        var sub = Rect(upgradeWindow, "Subtitle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(900f, 36f));
        Text(sub, "Persembahkan emas kepada patung kuno untuk menjadi lebih kuat.", 24, Muted);
        var upgradeGoldRt = Rect(upgradeWindow, "GoldText", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(900f, 40f));
        var upgradeGold = Text(upgradeGoldRt, "Emas kamu: 0", 28, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        var rows = new UpgradeRow[4];
        GameObject firstBuy = null;
        var types = new[] { UpgradeType.MaxHealth, UpgradeType.MaxMana, UpgradeType.Damage, UpgradeType.MoveSpeed };
        for (int i = 0; i < types.Length; i++)
        {
            var rowRt = Rect(upgradeWindow, $"Row_{types[i]}", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -184f - i * 112f), new Vector2(900f, 100f));
            Image(rowRt.gameObject, new Color(1f, 1f, 1f, 0.06f), Rounded);
            var nameRt = Rect(rowRt.gameObject, "Name", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(600f, 44f));
            var nameText = Text(nameRt, "", 30, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            var detailRt = Rect(rowRt.gameObject, "Detail", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(600f, 40f));
            var detailText = Text(detailRt, "", 24, Muted, TextAlignmentOptions.Left);

            var row = rowRt.gameObject.AddComponent<UpgradeRow>();
            var buy = Button(rowRt.gameObject, "BuyButton", "0 Emas", new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(230f, 66f), row.Buy, 25f);
            BuilderUtil.Set(row, "type", (int)types[i]);
            BuilderUtil.Set(row, "nameText", nameText);
            BuilderUtil.Set(row, "detailText", detailText);
            BuilderUtil.Set(row, "costText", buy.GetComponentInChildren<TextMeshProUGUI>());
            BuilderUtil.Set(row, "buyButton", buy);
            rows[i] = row;
            if (i == 0) firstBuy = buy.gameObject;
        }
        Button(upgradeWindow, "CloseButton", "Tutup [Esc]", new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(280f, 60f), ui.OnCloseDialogClicked, 25f);

        // ---------- Inventory ----------
        var inventoryPanel = BuildInventoryPanel(canvas, art, ui);

        // ---------- Pause panel ----------
        var (pauseOverlay, pauseWindow) = Panel(canvas, "PausePanel", new Vector2(1240f, 900f));
        Title(pauseWindow, "Jeda", -24f, Color.white);
        var pauseButtons = new (string name, string label, UnityAction action)[]
        {
            ("ResumeButton", "Lanjutkan", ui.OnResumeClicked), ("SaveButton", "Simpan Game", ui.OnSaveClicked),
            ("LoadButton", "Muat Game", ui.OnLoadClicked), ("SettingsButton", "Pengaturan", ui.OnSettingsClicked),
            ("RestartButton", "Ulangi", ui.OnRestartClicked), ("MenuButton", "Menu Utama", ui.OnMainMenuClicked),
            ("QuitButton", "Keluar Game", ui.OnQuitClicked),
        };
        GameObject resume = null;
        UnityEngine.UI.Button pauseLoad = null;
        for (int i = 0; i < pauseButtons.Length; i++)
        {
            var (name, label, action) = pauseButtons[i];
            var button = Button(pauseWindow, name, label, new Vector2(0f, 1f), new Vector2(210f, -140f - i * 72f), new Vector2(330f, 64f), action);
            if (i == 0) resume = button.gameObject;
            if (name == "LoadButton") pauseLoad = button;
        }
        var saveStatusRt = Rect(pauseWindow, "SaveStatus", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(45f, -610f), new Vector2(330f, 34f));
        var saveStatus = Text(saveStatusRt, "", 21, Gold);
        var controlsRt = Rect(pauseWindow, "Controls", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(45f, 36f), new Vector2(330f, 230f));
        Text(controlsRt, "<b>Kontrol</b>\nWASD / Panah: Gerak\nKlik Kiri / J: Pedang\nKlik Kanan / K: Panah\nE: Interaksi\n1 / 2: Potion\nI: Inventory\nM / Tab: Peta\nEsc: Jeda",
            20, Muted, TextAlignmentOptions.BottomLeft);

        var journalHeader = Rect(pauseWindow, "JournalHeader", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(420f, -110f), new Vector2(780f, 44f));
        PixelText(journalHeader, "Catatan Petunjuk", 30, Gold, TextAlignmentOptions.Left);
        var scroll = Rect(pauseWindow, "JournalScroll", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(420f, -160f), new Vector2(780f, 700f));
        Image(scroll.gameObject, Color.white, MenuArt.Load("UiSlot"), true);
        var scrollRect = scroll.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.scrollSensitivity = 30f;
        var viewport = Stretch(scroll.gameObject, "Viewport", new Vector2(16f, 16f), new Vector2(-16f, -16f));
        Image(viewport.gameObject, Color.white, null, true);
        viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        var journalRt = new GameObject("JournalText", typeof(RectTransform)).GetComponent<RectTransform>();
        journalRt.SetParent(content, false);
        var journalText = Text(journalRt, "", 22, new Color(0.93f, 0.9f, 0.84f), TextAlignmentOptions.TopLeft);
        scrollRect.viewport = viewport;
        scrollRect.content = content;

        // ---------- Game over & victory ----------
        var (gameOverOverlay, gameOverWindow) = Panel(canvas, "GameOverPanel", new Vector2(820f, 560f));
        Title(gameOverWindow, "Kamu Tewas...", -36f, new Color(1f, 0.4f, 0.35f), 60f);
        var goSub = Rect(gameOverWindow, "Subtitle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(740f, 40f));
        Text(goSub, "Pulau ini terlalu berbahaya. Jangan menyerah!", 26, Muted);
        var goStatsRt = Rect(gameOverWindow, "Stats", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(600f, 180f));
        var goStats = Text(goStatsRt, "", 26, Color.white);
        var retry = Button(gameOverWindow, "RetryButton", "Coba Lagi", new Vector2(0.5f, 0f), new Vector2(-255f, 70f), new Vector2(240f, 74f), ui.OnRestartClicked);
        var gameOverLoad = Button(gameOverWindow, "LoadButton", "Muat Game", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(240f, 74f), ui.OnLoadClicked);
        Button(gameOverWindow, "MenuButton", "Menu Utama", new Vector2(0.5f, 0f), new Vector2(255f, 70f), new Vector2(240f, 74f), ui.OnMainMenuClicked);

        var (victoryOverlay, victoryWindow) = Panel(canvas, "VictoryPanel", new Vector2(920f, 640f));
        Title(victoryWindow, "Kamu Berhasil Pulang!", -36f, Gold, 60f);
        var vSub = Rect(victoryWindow, "Story", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(820f, 90f));
        Text(vSub, "Ketiga kristal bersinar terang. Portal kuno terbuka dan cahayanya membawamu kembali ke rumah...", 26, Muted);
        var vStatsRt = Rect(victoryWindow, "Stats", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(600f, 180f));
        var vStats = Text(vStatsRt, "", 26, Color.white);
        var again = Button(victoryWindow, "PlayAgainButton", "Main Lagi", new Vector2(0.5f, 0f), new Vector2(-170f, 70f), new Vector2(300f, 74f), ui.OnRestartClicked);
        Button(victoryWindow, "MenuButton", "Menu Utama", new Vector2(0.5f, 0f), new Vector2(170f, 70f), new Vector2(300f, 74f), ui.OnMainMenuClicked);

        var settingsPanel = BuildSettingsPanel(canvas); // last, so it is drawn on top of the pause panel

        // ---------- Wire references ----------
        BuilderUtil.Set(ui, "settingsPanel", settingsPanel);
        BuilderUtil.Set(ui, "inventoryPanel", inventoryPanel);
        BuilderUtil.Set(ui, "pauseLoadButton", pauseLoad);
        BuilderUtil.Set(ui, "saveStatusText", saveStatus);
        BuilderUtil.Set(ui, "gameOverLoadButton", gameOverLoad);
        BuilderUtil.Set(ui, "healthFill", hp.fill);
        BuilderUtil.Set(ui, "manaFill", mp.fill);
        BuilderUtil.Set(ui, "healthText", hp.text);
        BuilderUtil.Set(ui, "manaText", mp.text);
        BuilderUtil.Set(ui, "goldText", goldText);
        BuilderUtil.Set(ui, "crystalText", crystalText);
        BuilderUtil.Set(ui, "crystalSegments", crystalSegments);
        BuilderUtil.Set(ui, "crystalEmptySprites", crystalEmpty);
        BuilderUtil.Set(ui, "crystalFullSprites", crystalFull);
        BuilderUtil.Set(ui, "healthPotionPips", healthPotionPips);
        BuilderUtil.Set(ui, "manaPotionPips", manaPotionPips);
        BuilderUtil.Set(ui, "pipSprites", pipSprites);
        BuilderUtil.Set(ui, "objectiveText", objectiveText);
        BuilderUtil.Set(ui, "promptRoot", prompt.gameObject);
        BuilderUtil.Set(ui, "promptText", promptText);
        BuilderUtil.Set(ui, "toastGroup", toastGroup);
        BuilderUtil.Set(ui, "toastText", toastText);
        BuilderUtil.Set(ui, "cluePanel", clueOverlay);
        BuilderUtil.Set(ui, "clueTitle", clueTitle);
        BuilderUtil.Set(ui, "clueBody", clueBody);
        BuilderUtil.Set(ui, "upgradePanel", upgradeOverlay);
        BuilderUtil.Set(ui, "upgradeGoldText", upgradeGold);
        BuilderUtil.Set(ui, "upgradeRows", rows);
        BuilderUtil.Set(ui, "upgradeFirstSelected", firstBuy);
        BuilderUtil.Set(ui, "pausePanel", pauseOverlay);
        BuilderUtil.Set(ui, "journalText", journalText);
        BuilderUtil.Set(ui, "pauseFirstSelected", resume);
        BuilderUtil.Set(ui, "gameOverPanel", gameOverOverlay);
        BuilderUtil.Set(ui, "gameOverStats", goStats);
        BuilderUtil.Set(ui, "gameOverFirstSelected", retry.gameObject);
        BuilderUtil.Set(ui, "victoryPanel", victoryOverlay);
        BuilderUtil.Set(ui, "victoryStats", vStats);
        BuilderUtil.Set(ui, "victoryFirstSelected", again.gameObject);

        // Panels start hidden (GameUI also hides them in Awake).
        foreach (var panel in new[] { clueOverlay, upgradeOverlay, pauseOverlay, gameOverOverlay, victoryOverlay })
            panel.SetActive(false);
        prompt.gameObject.SetActive(false);
        return ui;
    }

    /// <summary>Grid of item slots on the left; name, description and the use button of the selected item on the right.</summary>
    static InventoryPanel BuildInventoryPanel(GameObject canvas, AssetsBuilder.Art art, GameUI ui)
    {
        const int columns = 4, rows = 2;
        const float slotSize = 150f, gap = 16f;
        var topLeft = new Vector2(0f, 1f);

        var (overlay, window) = Panel(canvas, "InventoryPanel", new Vector2(1200f, 640f));
        var panel = overlay.AddComponent<InventoryPanel>();
        Title(window, "Inventory", -32f, Gold, 60f);

        var slots = new InventorySlot[columns * rows];
        for (int i = 0; i < slots.Length; i++)
        {
            var position = new Vector2(56f + i % columns * (slotSize + gap), -136f - i / columns * (slotSize + gap));
            var box = Rect(window, "Slot" + i, topLeft, topLeft, position, Vector2.one * slotSize);
            var boxImage = Image(box.gameObject, Color.white, MenuArt.Load("UiSlot"), true);
            var selectable = box.gameObject.AddComponent<UnityEngine.UI.Selectable>();
            selectable.targetGraphic = boxImage;
            var colors = selectable.colors;
            colors.normalColor = new Color(0.8f, 0.8f, 0.8f);
            colors.highlightedColor = colors.selectedColor = colors.pressedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f);
            selectable.colors = colors;

            var middle = new Vector2(0.5f, 0.5f);
            var icon = Image(Rect(box.gameObject, "Icon", middle, middle, new Vector2(0f, 10f), Vector2.one * 96f).gameObject, Color.white);
            var quantity = PixelText(Rect(box.gameObject, "Quantity", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 10f), new Vector2(120f, 36f)),
                "x1", 30f, Color.white, TextAlignmentOptions.BottomRight);
            var slot = box.gameObject.AddComponent<InventorySlot>();
            BuilderUtil.Set(slot, "frame", boxImage);
            BuilderUtil.Set(slot, "normalFrame", MenuArt.Load("UiSlot"));
            BuilderUtil.Set(slot, "selectedFrame", MenuArt.Load("UiPanel"));
            BuilderUtil.Set(slot, "icon", icon);
            BuilderUtil.Set(slot, "quantityText", quantity);
            slots[i] = slot;
        }

        var status = PixelText(Rect(window, "Status", topLeft, topLeft, new Vector2(56f, -478f), new Vector2(648f, 40f)),
            "", 30f, Muted, TextAlignmentOptions.Left);
        var itemName = PixelText(Rect(window, "ItemName", topLeft, topLeft, new Vector2(752f, -136f), new Vector2(400f, 50f)),
            "", 40f, Gold, TextAlignmentOptions.Left);
        var description = Text(Rect(window, "ItemDescription", topLeft, topLeft, new Vector2(752f, -200f), new Vector2(400f, 230f)),
            "", 26f, new Color(0.93f, 0.9f, 0.84f), TextAlignmentOptions.TopLeft);
        var use = Button(window, "UseButton", "Minum", topLeft, new Vector2(872f, -482f), new Vector2(240f, 72f), panel.OnUseClicked);
        Button(window, "CloseButton", "Tutup [I]", new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(280f, 64f), ui.OnCloseDialogClicked, 30f);

        BuilderUtil.Set(panel, "slots", slots);
        BuilderUtil.Set(panel, "nameText", itemName);
        BuilderUtil.Set(panel, "descriptionText", description);
        BuilderUtil.Set(panel, "useButton", use);
        BuilderUtil.Set(panel, "statusText", status);
        BuilderUtil.Set(panel, "healthPotionIcon", art.HealthPotion);
        BuilderUtil.Set(panel, "manaPotionIcon", art.ManaPotion);
        BuilderUtil.Set(panel, "crystalIcon", art.Crystal);
        BuilderUtil.Set(panel, "goldIcon", art.Coin);
        overlay.SetActive(false);
        return panel;
    }

    static void BuildMinimap(GameObject canvas, AssetsBuilder.Art art, Texture2D mapTexture, Vector2 worldSize)
    {
        // 4 UI pixels per map tile keeps the pixel-art map crisp.
        var mapSize = worldSize * 4f;
        const float padding = 6f;

        var backdrop = Stretch(canvas, "MapBackdrop");
        Image(backdrop.gameObject, new Color(0f, 0f, 0f, 0.78f));

        var panel = Rect(canvas, "Minimap", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f),
            mapSize + Vector2.one * padding * 2f);
        Image(panel.gameObject, HudColor, Rounded);

        var mapArea = Stretch(panel.gameObject, "Map", Vector2.one * padding, -Vector2.one * padding);
        var map = mapArea.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        map.texture = mapTexture;
        map.raycastTarget = false;

        var fog = Stretch(mapArea.gameObject, "Fog").gameObject.AddComponent<UnityEngine.UI.RawImage>();
        fog.raycastTarget = false;
        var icons = Stretch(mapArea.gameObject, "Icons");

        var marker = Rect(mapArea.gameObject, "PlayerMarker", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
        var markerImage = marker.gameObject.AddComponent<UnityEngine.UI.Image>();
        markerImage.sprite = art.MapDot;
        markerImage.raycastTarget = false;

        var label = Rect(panel.gameObject, "Label", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-4f, -2f), new Vector2(160f, 24f));
        Text(label, "[M] Peta", 17, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Right);

        var minimap = panel.gameObject.AddComponent<Minimap>();
        BuilderUtil.Set(minimap, "panel", panel);
        BuilderUtil.Set(minimap, "mapArea", mapArea);
        BuilderUtil.Set(minimap, "fogImage", fog);
        BuilderUtil.Set(minimap, "playerMarker", marker);
        BuilderUtil.Set(minimap, "iconLayer", icons);
        BuilderUtil.Set(minimap, "bigMapBackdrop", backdrop.gameObject);
        BuilderUtil.Set(minimap, "worldMax", worldSize);
        BuilderUtil.Set(minimap, "crystalChestIcon", art.Crystal);
        BuilderUtil.Set(minimap, "goldChestIcon", art.Coin);
        BuilderUtil.Set(minimap, "portalIcon", art.Portal);
        BuilderUtil.Set(minimap, "shrineIcon", art.Sparkle);
        backdrop.gameObject.SetActive(false);
    }

    // ===================================================================== Main menu

    public static void BuildMainMenu(AssetsBuilder.Art art, Sprite[] hero, Sprite[][] monsters)
    {
        var canvas = Canvas("MenuCanvas");
        var menu = canvas.AddComponent<MainMenuUI>();
        var center = new Vector2(0.5f, 0.5f);

        // ---------- Background: covers the screen at any aspect ratio, bottom edge fixed ----------
        var bg = Rect(canvas, "Background", center, center, Vector2.zero, new Vector2(1920f, 1080f));
        var fitter = bg.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
        fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 16f / 9f;
        Image(bg.gameObject, Color.white).sprite = MenuArt.Load("MenuBackground");
        var backdrop = bg.gameObject.AddComponent<MenuBackdrop>();

        UnityEngine.UI.Image Picture(string name, Sprite sprite, Vector2 position, Vector2 size, Color color)
        {
            var image = Image(Rect(canvas, name, center, center, position, size).gameObject, color);
            image.sprite = sprite;
            return image;
        }

        var cloudSprite = MenuArt.Load("MenuCloud");
        var clouds = new[] { new Vector2(-620f, 100f), new Vector2(180f, 60f), new Vector2(760f, 120f) }
            .Select((p, i) => Picture("Cloud" + i, cloudSprite, p, cloudSprite.rect.size * MenuArt.Scale, new Color(1f, 1f, 1f, 0.7f)).rectTransform)
            .ToArray();
        var stars = new[] { new Vector2(-820f, 440f), new Vector2(-660f, 330f), new Vector2(-330f, 480f), new Vector2(300f, 470f), new Vector2(860f, 460f) }
            .Select((p, i) => Picture("Star" + i, art.Sparkle, p, Vector2.one * 28f, Color.white).gameObject.AddComponent<CanvasGroup>())
            .ToArray();

        // Characters standing on the beach, playing their idle animation at 8 canvas units per pixel.
        void Character(string name, Sprite[] frames, float x, float y, bool flip)
        {
            Picture(name + "Shadow", art.Shadow, new Vector2(x, y), new Vector2(150f, 40f), Color.white);
            var image = Picture(name, frames[0], new Vector2(x, y), frames[0].rect.size * 8f, Color.white);
            image.rectTransform.pivot = frames[0].pivot / frames[0].rect.size; // the sprite's pivot is at the feet
            if (flip) image.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            BuilderUtil.Set(image.gameObject.AddComponent<UISpriteAnimator>(), "frames", frames);
        }
        Character("Hero", hero, -560f, -445f, false);
        for (int i = 0; i < monsters.Length; i++) Character("Monster" + i, monsters[i], 480f + i * 180f, -430f - i * 30f, true);

        // ---------- Title ----------
        var crystal = Picture("Crystal", art.Crystal, new Vector2(0f, 440f), art.Crystal.rect.size * 8f, Color.white);
        PixelText(Rect(canvas, "TitleShadow", center, center, new Vector2(0f, 284f), new Vector2(1500f, 170f)), "Pulau Kristal", 160f, new Color32(26, 14, 30, 255));
        var title = PixelText(Rect(canvas, "Title", center, center, new Vector2(0f, 300f), new Vector2(1500f, 170f)), "Pulau Kristal", 160f, Color.white);
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(new Color32(255, 236, 150, 255), new Color32(255, 236, 150, 255),
            new Color32(242, 160, 50, 255), new Color32(242, 160, 50, 255));
        PixelText(Rect(canvas, "Subtitle", center, center, new Vector2(0f, 190f), new Vector2(1300f, 50f)),
            "Terdampar. Cari harta karun. Temukan jalan pulang.", 30f, new Color(0.93f, 0.95f, 1f));

        // ---------- Buttons ----------
        var buttons = new (string name, string label, UnityAction action)[]
        {
            ("PlayButton", "Mulai Bermain", menu.OnPlayClicked), ("LoadButton", "Muat Game", menu.OnLoadClicked), ("SettingsButton", "Pengaturan", menu.OnSettingsClicked),
            ("HowToPlayButton", "Cara Bermain", menu.OnHowToPlayClicked), ("QuitButton", "Keluar", menu.OnQuitClicked),
        };
        GameObject play = null;
        for (int i = 0; i < buttons.Length; i++)
        {
            var (name, label, action) = buttons[i];
            var button = Button(canvas, name, label, center, new Vector2(0f, 80f - i * 98f), new Vector2(480f, 84f), action, 40f);
            if (i == 0) play = button.gameObject;
            if (name == "LoadButton") BuilderUtil.Set(menu, "loadButton", button);
        }
        BuilderUtil.Set(backdrop, "clouds", clouds);
        BuilderUtil.Set(backdrop, "stars", stars);
        BuilderUtil.Set(backdrop, "crystal", crystal.rectTransform);

        var (howOverlay, howWindow) = Panel(canvas, "HowToPlayPanel", new Vector2(1120f, 800f));
        Title(howWindow, "Cara Bermain", -24f, Gold);
        var bodyRt = Rect(howWindow, "Body", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1020f, 560f));
        Text(bodyRt,
            "<b><color=#FFD966>Tujuan</color></b>\n" +
            "Kapalmu karam dan kamu terdampar di sebuah pulau. Kumpulkan <b>3 kristal</b> dari peti harta karun " +
            "untuk menyalakan <b>portal kuno</b> di utara pulau, lalu masuki portalnya untuk pulang.\n\n" +
            "<b><color=#FFD966>Petunjuk & Puzzle</color></b>\n" +
            "Baca catatan, papan, dan prasasti (tanda <color=#FFD966>!</color>). Petunjuk akan menunjukkan lokasi harta, " +
            "urutan puzzle rune, dan tempat menggali harta terkubur.\n\n" +
            "<b><color=#FFD966>Emas & Potion</color></b>\n" +
            "Emas dipakai untuk upgrade di <b>Kuil Peningkatan</b> (patung dekat pantai). Potion darah dan mana " +
            "bisa ditemukan dari musuh, guci, dan peti kayu. Potion darah langsung menyembuhkan kalau kamu terluka; " +
            "kalau darah penuh, potion disimpan di inventory.\n\n" +
            "<b><color=#FFD966>Kontrol</color></b>\n" +
            "WASD: Gerak  •  Klik Kiri / J: Pedang  •  Klik Kanan / K: Panah (pakai mana)\n" +
            "E: Interaksi  •  1: Potion darah  •  2: Potion mana  •  I: Inventory  •  M: Peta  •  Esc: Jeda\n\n" +
            "Hati-hati! Kalau darahmu habis, permainan berakhir. Simpan progresmu lewat menu Jeda.",
            25, new Color(0.93f, 0.9f, 0.84f), TextAlignmentOptions.TopLeft);
        var back = Button(howWindow, "BackButton", "Kembali", new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(300f, 70f), menu.OnCloseHowToPlayClicked);
        howOverlay.SetActive(false);

        BuilderUtil.Set(menu, "settingsPanel", BuildSettingsPanel(canvas));
        BuilderUtil.Set(menu, "howToPlayPanel", howOverlay);
        BuilderUtil.Set(menu, "firstSelected", play);
        BuilderUtil.Set(menu, "howToPlayFirstSelected", back.gameObject);
    }
}
