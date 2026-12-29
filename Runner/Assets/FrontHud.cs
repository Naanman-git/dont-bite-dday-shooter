using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class FrontHud : MonoBehaviour
{
    DontBite game;
    Canvas canvas;
    CanvasScaler scaler;
    RectTransform safeRoot;
    Font uiFont;

    // Color palette (WWII gunmetal & storm steel matching reference)
    static readonly Color ColGunmetal = new Color(.08f, .10f, .12f, .89f);
    static readonly Color ColGunmetalDark = new Color(.05f, .06f, .08f, .94f);
    static readonly Color ColSteel = new Color(.48f, .54f, .60f, .95f);
    static readonly Color ColBrass = new Color(.91f, .67f, .30f, 1f);
    static readonly Color ColTeal = new Color(.22f, .54f, .62f, 1f);
    static readonly Color ColGreen = new Color(.24f, .76f, .34f, 1f);
    static readonly Color ColAmber = new Color(.95f, .74f, .24f, 1f);
    static readonly Color ColRed = new Color(.84f, .23f, .20f, 1f);
    static readonly Color ColIvory = new Color(.96f, .95f, .93f, 1f);
    static readonly Color ColMuted = new Color(.70f, .74f, .78f, .92f);

    // Procedural sprites
    Sprite spAngledLeft, spAngledRight, spAngledSym, spRect, spRing, spEdgeVignette;
    Sprite spTrapLeft, spTrapRight, spSlantSegLeft, spSlantSegRight, spBorderBox;

    // HUD roots & smooth transition groups
    GameObject attractRoot, playRoot, scoreRoot, padRoot, desktopHintObj, freeCamRoot, controlsModal, boardRoot;
    CanvasGroup attractCg, playCg, scoreCg, boardCg;
    Image damageEdge, stancePillBg;
    Text stancePillTxt, enemyChevronTxt, enemyArmorTxt;
    bool lastFreeCam, lastBoardMode, controlsOpen;
    InputField attractTagInput, scoreTagInput;
    readonly Text[] board75Texts = new Text[5];
    readonly Text[] board150Texts = new Text[5];
    readonly Image[] board75Bgs = new Image[5];
    readonly Image[] board150Bgs = new Image[5];
    Text boardLiveTxt;
    float nextBoardUiRefresh;

    public bool IsTypingCallsign =>
        (attractTagInput != null && attractTagInput.isFocused) ||
        (scoreTagInput != null && scoreTagInput.isFocused);

    // Top health bars (10 slanted parallelogram segments matching reference)
    RectTransform playerPanel, enemyPanel, centerPanel;
    readonly Image[] playerSegs = new Image[10];
    readonly Image[] enemySegs = new Image[10];
    Text playerValTxt, enemyValTxt;
    float pFillSmooth = 1f, pGhostSmooth = 1f, eFillSmooth = 1f, eGhostSmooth = 1f;

    // Top-center compact timer/score cluster
    Text timerTxt, scoreTxt, multTxt, surgeTxt, wavesTxt, attractBestTxt;
    Image multBg, surgeBg;
    int lastStreakSeen;
    float multPop;

    // Bottom HUD
    Text ammoTxt, hintTxt, statusTxt, reloadLabel, zoomLabel;
    Image[] bulletPips;
    Image reloadRing, reloadBtnBg, zoomBtnBg;
    CanvasGroup hintGroup;
    Button reloadBtn, zoomBtn;
    bool lastPortrait;

    // Video-matched tactical feedback (crosshair, hit-marker, overhead enemy bar, floating popups)
    RectTransform crosshairRoot, hitMarkerRoot, enemyWorldBar, duckBtnRoot;
    readonly Image[] crosshairTicks = new Image[4];
    readonly Image[] hitMarkerTicks = new Image[4];
    Image enemyWorldFill, duckBtnBg;
    Text duckBtnTxt, dangerTxt;
    sealed class ActivePopup { public Text txt; public RectTransform rt; public Vector2 pos; public float age, life; public Color color; }
    readonly List<ActivePopup> activePopups = new List<ActivePopup>();

    // Score overlay
    Text scoreModeTxt, scoreFinalTxt, scoreBreakdownTxt, scoreCountdownTxt;
    readonly Text[] rankTexts = new Text[5];
    readonly Image[] rankBgs = new Image[5];
    Image scoreAutoBar;
    DontBite.GameState lastState = (DontBite.GameState)(-1);

    public void Bind(DontBite owner)
    {
        game = owner;
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureEventSystem();
        BuildSprites();
        BuildCanvas();
        ApplyResponsiveLayout(true);
        RefreshStateVisibility(true);
    }

    void EnsureEventSystem()
    {
        var es = FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var obj = new GameObject("EventSystem");
            es = obj.AddComponent<EventSystem>();
            obj.AddComponent<InputSystemUIInputModule>();
        }
        else if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    void BuildSprites()
    {
        spRect = MakeSprite(Texture2D.whiteTexture, Vector4.zero);
        spAngledLeft = MakeChamferPanel(128, 64, 18, false, true, false, false);
        spAngledRight = MakeChamferPanel(128, 64, 18, true, false, false, false);
        spAngledSym = MakeChamferPanel(128, 64, 14, true, true, true, true);
        spRing = MakeRingSprite(128, 0.72f, 0.96f);
        spEdgeVignette = MakeEdgeVignetteSprite(128);
        spTrapLeft = MakeBevelTrapezoid(256, 68, 42, true);
        spTrapRight = MakeBevelTrapezoid(256, 68, 42, false);
        spSlantSegLeft = MakeSlantedSegment(32, 32, 9, true);
        spSlantSegRight = MakeSlantedSegment(32, 32, 9, false);
        spBorderBox = MakeBorderedRoundedBox(128, 48, 8);
    }

    static Sprite MakeSprite(Texture2D tex, Vector4 border)
    {
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    static Sprite MakeBevelTrapezoid(int w, int h, int slope, bool cutRight)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        float border = 2.6f;
        for (int y = 0; y < h; y++)
        {
            float ny = y / (float)(h - 1);
            float cut = (1f - ny) * slope;
            float left = cutRight ? 0f : cut;
            float right = cutRight ? (w - 1 - cut) : (w - 1);
            for (int x = 0; x < w; x++)
            {
                if (x < left || x > right) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                bool isEdge = x < left + border || x > right - border || y < border || y > h - 1 - border;
                if (isEdge) px[y * w + x] = new Color32(168, 178, 188, 240);
                else
                {
                    byte v = (byte)(32 + ny * 22);
                    px[y * w + x] = new Color32(v, (byte)(v + 5), (byte)(v + 10), 216);
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return MakeSprite(tex, Vector4.zero);
    }

    static Sprite MakeSlantedSegment(int w, int h, int slant, bool leanRight)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float ny = y / (float)(h - 1);
            float offset = leanRight ? ny * slant : (1f - ny) * slant;
            float left = offset + 1f;
            float right = w - 1f - slant + offset;
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(Mathf.Min(x - left + .8f, right - x + .8f));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return MakeSprite(tex, Vector4.zero);
    }

    static Sprite MakeBorderedRoundedBox(int w, int h, int r)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(r - x, 0, x - (w - 1 - r));
                float dy = Mathf.Max(r - y, 0, y - (h - 1 - r));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist > r + .5f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                bool isEdge = dist > r - 1.5f || (x < 2 || x > w - 3 || y < 2 || y > h - 3);
                if (isEdge) px[y * w + x] = new Color32(204, 212, 220, 226);
                else px[y * w + x] = new Color32(18, 22, 27, 200);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        int b = r + 3;
        return MakeSprite(tex, new Vector4(b, b, b, b));
    }

    static Sprite MakeChamferPanel(int w, int h, int cut, bool cutTL, bool cutTR, bool cutBL, bool cutBR)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool inside = true;
                if (cutBL && x + y < cut) inside = false;
                if (cutBR && (w - 1 - x) + y < cut) inside = false;
                if (cutTL && x + (h - 1 - y) < cut) inside = false;
                if (cutTR && (w - 1 - x) + (h - 1 - y) < cut) inside = false;
                px[y * w + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        int b = Mathf.Min(cut + 2, 24);
        return MakeSprite(tex, new Vector4(b, 8, b, 8));
    }

    static Sprite MakeRingSprite(int size, float innerR, float outerR)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float half = (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((d - innerR) * 18f) * Mathf.Clamp01((outerR - d) * 18f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return MakeSprite(tex, Vector4.zero);
    }

    static Sprite MakeEdgeVignetteSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float half = (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((d - .52f) / .65f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return MakeSprite(tex, Vector4.zero);
    }

    void BuildCanvas()
    {
        var cObj = new GameObject("Front HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cObj.transform.SetParent(transform, false);
        canvas = cObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        scaler = cObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;

        damageEdge = MakeImage("Damage Vignette", cObj.transform, spEdgeVignette, new Color(.85f, .08f, .05f, 0f));
        damageEdge.raycastTarget = false;
        Stretch(damageEdge.rectTransform);

        safeRoot = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
        safeRoot.SetParent(cObj.transform, false);
        Stretch(safeRoot);

        // Crisp 4-tick aiming crosshair (follows pointer, hidden while ducked)
        crosshairRoot = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        crosshairRoot.SetParent(cObj.transform, false);
        Anchor(crosshairRoot, new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f), Vector2.zero, new Vector2(44, 44));
        Vector2[] tickPos = { new Vector2(0, 11), new Vector2(0, -11), new Vector2(-11, 0), new Vector2(11, 0) };
        Vector2[] tickSize = { new Vector2(2, 9), new Vector2(2, 9), new Vector2(9, 2), new Vector2(9, 2) };
        for (int i = 0; i < 4; i++)
        {
            var tk = MakeImage("Tick" + i, crosshairRoot, spRect, new Color(1f, 1f, 1f, .92f));
            tk.raycastTarget = false;
            Anchor(tk.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), tickPos[i], tickSize[i]);
            crosshairTicks[i] = tk;
        }

        // Hit-marker X (white body hit / bright red headshot crit)
        hitMarkerRoot = new GameObject("HitMarker", typeof(RectTransform)).GetComponent<RectTransform>();
        hitMarkerRoot.SetParent(crosshairRoot, false);
        Anchor(hitMarkerRoot, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(36, 36));
        Vector2[] hmPos = { new Vector2(7, 7), new Vector2(-7, 7), new Vector2(7, -7), new Vector2(-7, -7) };
        float[] hmRot = { 45f, -45f, -45f, 45f };
        for (int i = 0; i < 4; i++)
        {
            var hm = MakeImage("HM" + i, hitMarkerRoot, spRect, Color.white);
            hm.raycastTarget = false;
            Anchor(hm.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), hmPos[i], new Vector2(10, 2.5f));
            hm.rectTransform.localRotation = Quaternion.Euler(0, 0, hmRot[i]);
            hitMarkerTicks[i] = hm;
        }
        hitMarkerRoot.gameObject.SetActive(false);

        // Overhead world-projected enemy micro health bar (matches video 00:06)
        var ewbTrack = MakeImage("EnemyWorldBar", cObj.transform, spRect, new Color(.06f, .07f, .09f, .86f));
        ewbTrack.raycastTarget = false;
        enemyWorldBar = ewbTrack.rectTransform;
        Anchor(enemyWorldBar, new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f), Vector2.zero, new Vector2(74, 8));
        enemyWorldFill = MakeImage("Fill", enemyWorldBar, spRect, ColGreen);
        enemyWorldFill.type = Image.Type.Filled;
        enemyWorldFill.fillMethod = Image.FillMethod.Horizontal;
        enemyWorldFill.fillAmount = 1f;
        enemyWorldFill.raycastTarget = false;
        Stretch(enemyWorldFill.rectTransform);
        enemyChevronTxt = MakeText("TargetChevron", enemyWorldBar, "▼", 20, TextAnchor.LowerCenter, ColBrass, FontStyle.Bold);
        Anchor(enemyChevronTxt.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(34, 24));
        enemyArmorTxt = MakeText("ArmorTag", enemyWorldBar, "ARMOR", 10, TextAnchor.MiddleCenter, new Color(.48f, .92f, 1f, 1f), FontStyle.Bold);
        Anchor(enemyArmorTxt.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -2), new Vector2(68, 14));
        enemyArmorTxt.gameObject.SetActive(false);
        enemyWorldBar.gameObject.SetActive(false);

        // Danger telegraph label right under top-center timer
        dangerTxt = MakeText("DangerTxt", cObj.transform, "INCOMING — DUCK!", 20, TextAnchor.MiddleCenter, new Color(1f, .30f, .22f, 1f), FontStyle.Bold);
        Anchor(dangerTxt.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -104), new Vector2(280, 30));
        dangerTxt.gameObject.SetActive(false);

        BuildPlayHud();
        BuildAttractOverlay();
        BuildScoreOverlay();
        BuildFreeCamOverlay();
        BuildControlsModal();
        BuildBoardOverlay();
    }

    void BuildPlayHud()
    {
        playRoot = new GameObject("Play HUD", typeof(RectTransform), typeof(CanvasGroup));
        playCg = playRoot.GetComponent<CanvasGroup>();
        playRoot.transform.SetParent(safeRoot, false);
        Stretch(playRoot.GetComponent<RectTransform>());

        // Top-Left: YOUR HEALTH (angled beveled gunmetal trapezoid + 10 slanted green segments)
        var pImg = MakeImage("Player Health", playRoot.transform, spTrapLeft, Color.white);
        pImg.raycastTarget = false;
        playerPanel = pImg.rectTransform;
        Anchor(playerPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -16), new Vector2(316, 76));
        var pLabel = MakeText("Label", playerPanel, "YOUR HEALTH", 15, TextAnchor.UpperLeft, ColIvory, FontStyle.Normal);
        Anchor(pLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(-100, 22));
        playerValTxt = MakeText("Value", playerPanel, "100", 20, TextAnchor.UpperRight, ColIvory, FontStyle.Normal);
        Anchor(playerValTxt.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-42, -8), new Vector2(72, 24));
        CreateSlantedSegments(playerPanel, 10, true, new Vector2(16, 12), 232f, 24f, ColGreen, playerSegs);

        // Top-Right: ENEMY HEALTH (mirrored beveled gunmetal trapezoid + 10 slanted red segments)
        var eImg = MakeImage("Enemy Health", playRoot.transform, spTrapRight, Color.white);
        eImg.raycastTarget = false;
        enemyPanel = eImg.rectTransform;
        Anchor(enemyPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(316, 76));
        var eLabel = MakeText("Label", enemyPanel, "ENEMY HEALTH", 15, TextAnchor.UpperLeft, ColIvory, FontStyle.Normal);
        Anchor(eLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(44, -10), new Vector2(-100, 22));
        enemyValTxt = MakeText("Value", enemyPanel, "100", 20, TextAnchor.UpperRight, ColIvory, FontStyle.Normal);
        Anchor(enemyValTxt.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -8), new Vector2(72, 24));
        CreateSlantedSegments(enemyPanel, 10, false, new Vector2(68, 12), 232f, 24f, ColRed, enemySegs);

        // Top-Center: Sleek compact translucent Timer + Score + Streak pill
        var cImg = MakeImage("Score Cluster", playRoot.transform, spBorderBox, Color.white);
        cImg.type = Image.Type.Sliced;
        cImg.raycastTarget = false;
        centerPanel = cImg.rectTransform;
        Anchor(centerPanel, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(246, 54));

        timerTxt = MakeText("Timer", centerPanel, "1:15", 26, TextAnchor.MiddleLeft, ColIvory, FontStyle.Bold);
        Anchor(timerTxt.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(16, 0), new Vector2(86, 36));

        var scoreCaption = MakeText("ScoreCap", centerPanel, "SCORE", 10, TextAnchor.UpperRight, ColMuted, FontStyle.Bold);
        Anchor(scoreCaption.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -6), new Vector2(90, 14));

        scoreTxt = MakeText("ScoreVal", centerPanel, "0", 20, TextAnchor.LowerRight, ColBrass, FontStyle.Bold);
        Anchor(scoreTxt.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 6), new Vector2(110, 26));

        multBg = MakeImage("MultiplierBg", centerPanel, spRect, new Color(.19f, .24f, .28f, .92f));
        Anchor(multBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(-46, -5), new Vector2(88, 19));
        multTxt = MakeText("Multiplier", multBg.transform, "STREAK x1", 10, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(multTxt.rectTransform);

        var waveBg = MakeImage("WavesBg", centerPanel, spRect, new Color(.12f, .28f, .38f, .92f));
        Anchor(waveBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(46, -5), new Vector2(88, 19));
        wavesTxt = MakeText("WavesTxt", waveBg.transform, "0 / 9 DOWN", 10, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(wavesTxt.rectTransform);

        surgeBg = MakeImage("SurgeBg", centerPanel, spRect, ColRed);
        Anchor(surgeBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(96, 17));
        surgeTxt = MakeText("SurgeTxt", surgeBg.transform, "2x FINAL 15s", 10, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(surgeTxt.rectTransform);
        surgeBg.gameObject.SetActive(false);

        // Bottom-Left: Clean bordered box "Ammo  6 / 6" matching reference + subtle bullet pips
        var ammoImg = MakeImage("Ammo Panel", playRoot.transform, spBorderBox, Color.white);
        ammoImg.type = Image.Type.Sliced;
        ammoImg.raycastTarget = false;
        var ammoPanel = ammoImg.rectTransform;
        Anchor(ammoPanel, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 16), new Vector2(174, 52));
        ammoTxt = MakeText("AmmoText", ammoPanel, "Ammo   6 / 6", 18, TextAnchor.MiddleCenter, ColIvory, FontStyle.Normal);
        Anchor(ammoTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(0, 4), new Vector2(-12, -10));

        bulletPips = new Image[DontBite.MagazineSize];
        for (int i = 0; i < bulletPips.Length; i++)
        {
            var pip = MakeImage("Pip" + i, ammoPanel, spRect, ColBrass);
            Anchor(pip.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(20 + i * 23, 6), new Vector2(16, 4));
            bulletPips[i] = pip;
        }

        // Bottom-Center: Status toast + diegetic stance rhythm pill + "Hold to duck, release to fire"
        var statusBg = MakeImage("StatusBg", playRoot.transform, spBorderBox, new Color(1, 1, 1, .86f));
        statusBg.type = Image.Type.Sliced;
        Anchor(statusBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 102), new Vector2(310, 26));
        statusTxt = MakeText("StatusTxt", statusBg.transform, "", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(statusTxt.rectTransform);

        stancePillBg = MakeImage("StancePill", playRoot.transform, spRect, new Color(.14f, .52f, .28f, .92f));
        stancePillBg.raycastTarget = false;
        Anchor(stancePillBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 68), new Vector2(180, 26));
        stancePillTxt = MakeText("StanceTxt", stancePillBg.transform, "●  COVERED", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(stancePillTxt.rectTransform);

        var hintObj = new GameObject("DuckHint", typeof(RectTransform), typeof(CanvasGroup));
        hintObj.transform.SetParent(playRoot.transform, false);
        hintGroup = hintObj.GetComponent<CanvasGroup>();
        var hintBg = hintObj.AddComponent<Image>();
        hintBg.sprite = spBorderBox;
        hintBg.type = Image.Type.Sliced;
        hintBg.color = Color.white;
        hintBg.raycastTarget = false;
        Anchor(hintObj.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(312, 46));
        hintTxt = MakeText("HintTxt", hintObj.transform, "Hold to duck, release to fire", 17, TextAnchor.MiddleCenter, ColIvory, FontStyle.Normal);
        Stretch(hintTxt.rectTransform);

        desktopHintObj = new GameObject("KeyLegend", typeof(RectTransform));
        desktopHintObj.transform.SetParent(playRoot.transform, false);
        Anchor(desktopHintObj.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 1), new Vector2(460, 14));
        var legend = MakeText("LegendTxt", desktopHintObj.transform, "A/D Move • W Peek • S Duck • Space/Click Fire • Z Zoom • R Reload • V Free Cam", 10, TextAnchor.MiddleCenter, ColMuted, FontStyle.Normal);
        Stretch(legend.rectTransform);

        // Bottom-Right: Clean bordered button "Reload (R)" + compact Zoom (Z)
        reloadBtn = MakeActionButton("ReloadBtn", playRoot.transform, spBorderBox, Color.white, ColBrass, out reloadBtnBg);
        Anchor(reloadBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 16), new Vector2(158, 52));
        reloadBtn.onClick.AddListener(() => game.TriggerReload());
        reloadLabel = MakeText("ReloadLabel", reloadBtn.transform, "Reload (R)", 18, TextAnchor.MiddleCenter, ColIvory, FontStyle.Normal);
        Anchor(reloadLabel.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(.5f, .5f), Vector2.zero, new Vector2(-16, -6));

        reloadRing = MakeImage("ReloadRing", reloadBtn.transform, spRing, ColBrass);
        reloadRing.type = Image.Type.Filled;
        reloadRing.fillMethod = Image.FillMethod.Radial360;
        reloadRing.fillOrigin = (int)Image.Origin360.Top;
        reloadRing.fillClockwise = true;
        reloadRing.fillAmount = 0f;
        reloadRing.raycastTarget = false;
        Anchor(reloadRing.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(14, 0), new Vector2(32, 32));
        reloadRing.gameObject.SetActive(false);

        zoomBtn = MakeActionButton("ZoomBtn", playRoot.transform, spBorderBox, new Color(1, 1, 1, .9f), ColSteel, out zoomBtnBg);
        Anchor(zoomBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-186, 16), new Vector2(102, 52));
        zoomBtn.onClick.AddListener(() => game.ToggleZoom());
        zoomLabel = MakeText("ZoomLabel", zoomBtn.transform, "Zoom (Z)", 14, TextAnchor.MiddleCenter, ColIvory, FontStyle.Normal);
        Stretch(zoomLabel.rectTransform);

        var helpBtn = MakeActionButton("PlayControlsBtn", playRoot.transform, spBorderBox, new Color(1, 1, 1, .84f), ColBrass, out _);
        Anchor(helpBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-296, 16), new Vector2(44, 52));
        helpBtn.onClick.AddListener(ToggleControls);
        var helpTxt = MakeText("HelpTxt", helpBtn.transform, "?", 20, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(helpTxt.rectTransform);

        // Mobile Duck / Peek hold toggle button (matches video ↑ / ↓ cover button)
        var duckBg = MakeImage("DuckBtn", playRoot.transform, spBorderBox, new Color(1, 1, 1, .92f));
        duckBg.type = Image.Type.Sliced;
        duckBtnBg = duckBg;
        duckBtnRoot = duckBg.rectTransform;
        Anchor(duckBtnRoot, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-18, 78), new Vector2(158, 48));
        duckBtnTxt = MakeText("DuckTxt", duckBtnRoot, "▲  PEEK", 15, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(duckBtnTxt.rectTransform);
        var duckTrigger = duckBg.gameObject.AddComponent<HoldTrigger>();
        duckTrigger.Callback = pressed => game.SetVirtualDuck(pressed);

        // Mobile touch D-pad (only visible on touch/portrait screens)
        padRoot = new GameObject("Touch Pad", typeof(RectTransform));
        padRoot.transform.SetParent(playRoot.transform, false);
        Anchor(padRoot.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 82), new Vector2(276, 56));
        string[] labels = { "A", "W", "S", "D" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var padBtn = MakeHoldPadButton("Pad" + labels[i], padRoot.transform, labels[i], pressed => game.SetVirtualPad(idx, pressed));
            Anchor(padBtn, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(i * 68, 0), new Vector2(60, 54));
        }
    }

    void BuildAttractOverlay()
    {
        attractRoot = new GameObject("Attract Overlay", typeof(RectTransform), typeof(CanvasGroup));
        attractCg = attractRoot.GetComponent<CanvasGroup>();
        attractRoot.transform.SetParent(safeRoot, false);
        Stretch(attractRoot.GetComponent<RectTransform>());

        // Sleek unified top-left nav pill (replaces 3 scattered floating boxes!)
        var navPill = MakeImage("NavPill", attractRoot.transform, spBorderBox, new Color(.06f, .08f, .10f, .86f));
        navPill.type = Image.Type.Sliced;
        Anchor(navPill.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -16), new Vector2(382, 42));

        var freeBtn = MakeActionButton("FreeCamBtn", navPill.transform, spRect, new Color(1, 1, 1, .06f), ColBrass, out _);
        Anchor(freeBtn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(6, 0), new Vector2(124, 32));
        freeBtn.onClick.AddListener(() => game.ToggleFreeCam());
        var freeTxt = MakeText("FreeTxt", freeBtn.transform, "FREE CAM  [V]", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(freeTxt.rectTransform);

        var ctrlBtn = MakeActionButton("ControlsBtn", navPill.transform, spRect, new Color(1, 1, 1, .06f), ColBrass, out _);
        Anchor(ctrlBtn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(134, 0), new Vector2(128, 32));
        ctrlBtn.onClick.AddListener(ToggleControls);
        var ctrlTxt = MakeText("CtrlTxt", ctrlBtn.transform, "CONTROLS  [C]", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(ctrlTxt.rectTransform);

        var boardBtn = MakeActionButton("BoardBtn", navPill.transform, spRect, new Color(.22f, .54f, .62f, .28f), ColTeal, out _);
        Anchor(boardBtn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(266, 0), new Vector2(110, 32));
        boardBtn.onClick.AddListener(() => game.ToggleBoardMode());
        var boardTxt = MakeText("BoardTxt", boardBtn.transform, "BOARD  [B]", 12, TextAnchor.MiddleCenter, new Color(.70f, .92f, .98f, 1f), FontStyle.Bold);
        Stretch(boardTxt.rectTransform);

        var bestPanel = MakePanel("BestBadge", attractRoot.transform, spAngledRight, ColGunmetal, ColBrass);
        Anchor(bestPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(288, 52));
        attractBestTxt = MakeText("BestTxt", bestPanel, "BEST  75s: —   150s: —", 13, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(attractBestTxt.rectTransform);

        // Bold crisp hero dock with Cloud9-esports framing
        var dock = MakePanel("Attract Dock", attractRoot.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(dock, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 22), new Vector2(600, 224));

        var eyebrow = MakeText("Eyebrow", dock, "CLOUD9 × JETBRAINS  •  3D TACTICAL PEEK TRAINER", 11, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(eyebrow.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(-24, 16));

        var title = MakeText("Title", dock, "DON'T BITE", 44, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -30), new Vector2(-24, 52));

        var sub = MakeText("Subtitle", dock, "Hold to duck  •  Release to peek & fire  •  6-round mag", 14, TextAnchor.UpperCenter, ColMuted, FontStyle.Bold);
        Anchor(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -84), new Vector2(-28, 22));

        var tagRowLbl = MakeText("TagLbl", dock, "PLAYER TAG", 12, TextAnchor.MiddleRight, ColBrass, FontStyle.Bold);
        Anchor(tagRowLbl.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(-10, 92), new Vector2(140, 30));
        attractTagInput = MakeCallsignInput("AttractTagInput", dock, game.Callsign, val => game.SetCallsign(val, false));
        Anchor(attractTagInput.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(0, 92), new Vector2(96, 30));

        var boothBtn = MakeActionButton("BoothBtn", dock, spAngledLeft, ColBrass, ColIvory, out _);
        Anchor(boothBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(-10, 18), new Vector2(262, 62));
        boothBtn.onClick.AddListener(() => game.StartBooth());
        var boothTxt = MakeText("BoothTxt", boothBtn.transform, "PLAY BOOTH  •  1:15", 17, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(boothTxt.rectTransform);

        var compBtn = MakeActionButton("CompBtn", dock, spAngledRight, ColTeal, ColIvory, out _);
        Anchor(compBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(10, 18), new Vector2(262, 62));
        compBtn.onClick.AddListener(() => game.StartCompetitive());
        var compTxt = MakeText("CompTxt", compBtn.transform, "COMPETITIVE  •  2:30", 17, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(compTxt.rectTransform);
    }

    InputField MakeCallsignInput(string name, Transform parent, string initial, System.Action<string> onChanged)
    {
        var bg = MakeImage(name, parent, spBorderBox, Color.white);
        bg.type = Image.Type.Sliced;
        var input = bg.gameObject.AddComponent<InputField>();
        var txt = MakeText("Text", bg.transform, initial, 17, TextAnchor.MiddleCenter, ColBrass, FontStyle.Bold);
        Stretch(txt.rectTransform);
        txt.supportRichText = false;
        input.textComponent = txt;
        input.characterLimit = 3;
        input.contentType = InputField.ContentType.Alphanumeric;
        input.text = initial;
        input.onValueChanged.AddListener(v =>
        {
            string up = DontBite.SanitizeCallsign(v);
            if (up != v) input.SetTextWithoutNotify(up);
        });
        input.onEndEdit.AddListener(v =>
        {
            onChanged?.Invoke(v);
            input.SetTextWithoutNotify(game.Callsign);
        });
        return input;
    }

    void BuildBoardOverlay()
    {
        boardRoot = new GameObject("Booth Board Overlay", typeof(RectTransform), typeof(CanvasGroup));
        boardCg = boardRoot.GetComponent<CanvasGroup>();
        boardRoot.transform.SetParent(safeRoot, false);
        Stretch(boardRoot.GetComponent<RectTransform>());

        var dim = MakeImage("Dim", boardRoot.transform, spRect, new Color(.03f, .05f, .07f, .78f));
        Stretch(dim.rectTransform);

        var hdr = MakeText("BoardTitle", boardRoot.transform, "DON'T BITE  •  BOOTH LEADERBOARD", 34, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -28), new Vector2(-40, 44));

        boardLiveTxt = MakeText("BoardLive", boardRoot.transform, "ATTRACT MODE  •  READY FOR NEXT PLAYER", 16, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(boardLiveTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -76), new Vector2(-40, 26));

        var p75 = MakePanel("Board75", boardRoot.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(p75, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(1, .5f), new Vector2(-18, -20), new Vector2(460, 356));
        var h75 = MakeText("H75", p75, "BOOTH MODE  •  1:15 (75s)", 18, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(h75.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -20), new Vector2(-24, 28));
        for (int i = 0; i < 5; i++)
        {
            var rBg = MakeImage("B75_" + i, p75, spRect, new Color(.14f, .18f, .22f, .88f));
            Anchor(rBg.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -64 - i * 54), new Vector2(410, 44));
            var rTxt = MakeText("Txt", rBg.transform, "", 20, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
            Stretch(rTxt.rectTransform);
            board75Bgs[i] = rBg;
            board75Texts[i] = rTxt;
        }

        var p150 = MakePanel("Board150", boardRoot.transform, spAngledSym, ColGunmetalDark, ColTeal);
        Anchor(p150, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, .5f), new Vector2(18, -20), new Vector2(460, 356));
        var h150 = MakeText("H150", p150, "COMPETITIVE  •  2:30 (150s)", 18, TextAnchor.UpperCenter, new Color(.45f, .78f, .86f, 1f), FontStyle.Bold);
        Anchor(h150.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -20), new Vector2(-24, 28));
        for (int i = 0; i < 5; i++)
        {
            var rBg = MakeImage("B150_" + i, p150, spRect, new Color(.14f, .18f, .22f, .88f));
            Anchor(rBg.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -64 - i * 54), new Vector2(410, 44));
            var rTxt = MakeText("Txt", rBg.transform, "", 20, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
            Stretch(rTxt.rectTransform);
            board150Bgs[i] = rBg;
            board150Texts[i] = rTxt;
        }

        var exitBtn = MakeActionButton("ExitBoardBtn", boardRoot.transform, spBorderBox, ColBrass, ColIvory, out _);
        Anchor(exitBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(150, 44));
        exitBtn.onClick.AddListener(() => game.ToggleBoardMode());
        var exitTxt = MakeText("ExitBoardTxt", exitBtn.transform, "EXIT  (B)", 14, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(exitTxt.rectTransform);

        var tip = MakeText("BoardTip", boardRoot.transform, "WebGL dual-screen: open  board.html  on Monitor 2  (BroadcastChannel: dont-bite-booth)", 12, TextAnchor.LowerCenter, ColMuted, FontStyle.Normal);
        Anchor(tip.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(-40, 20));
        boardRoot.SetActive(false);
    }

    void RefreshScoreRows(List<DontBite.ScoreEntry> entries, Image[] bgs, Text[] texts, int highlightRank)
    {
        for (int i = 0; i < 5; i++)
        {
            bool has = entries != null && i < entries.Count;
            bool isCurrent = has && i == highlightRank;
            bgs[i].color = isCurrent ? new Color(.91f, .67f, .30f, .28f) : new Color(.14f, .18f, .22f, .86f);
            texts[i].color = isCurrent ? ColBrass : (has ? ColIvory : ColMuted);
            texts[i].text = has ? $"#{i + 1}    {entries[i].tag,-3}    {entries[i].score:N0} PTS" : $"#{i + 1}    ---    —";
        }
    }

    public void ToggleControls()
    {
        controlsOpen = !controlsOpen;
        if (controlsModal != null) controlsModal.SetActive(controlsOpen);
    }

    void BuildControlsModal()
    {
        controlsModal = new GameObject("Controls Modal", typeof(RectTransform));
        controlsModal.transform.SetParent(safeRoot, false);
        Stretch(controlsModal.GetComponent<RectTransform>());

        var dim = MakeImage("Dim", controlsModal.transform, spRect, new Color(0f, 0f, 0f, .62f));
        Stretch(dim.rectTransform);

        var card = MakePanel("Controls Card", controlsModal.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(card, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 446));

        var hdr = MakeText("Hdr", card, "CONTROLS & HOW TO PLAY", 26, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -18), new Vector2(-32, 36));

        string[] rows =
        {
            "A  /  D   —   Move left & right behind cover",
            "Hold SPACE  /  S  /  Right-Click   —   Duck safely behind brick wall",
            "Release SPACE  or  Left-Click   —   Peek & fire (6-round magazine)",
            "R   —   Reload magazine (1.25s)   •   Z   —   Toggle zoomed ADS scope",
            "V   —   Free Cam Spectator  (WASD Fly • Drag Mouse • Q/E Height • Shift Fast)",
            "B   —   Booth Leaderboard View  (plus Web/board.html second-screen sync)",
            "Mobile / Touch   —   Hold Duck button, tap enemies to fire, tap Reload"
        };
        for (int i = 0; i < rows.Length; i++)
        {
            var rBg = MakeImage("CRow" + i, card, spRect, new Color(.14f, .18f, .22f, .86f));
            Anchor(rBg.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -68 - i * 36), new Vector2(548, 30));
            var rTxt = MakeText("Txt", rBg.transform, rows[i], 14, TextAnchor.MiddleLeft, ColIvory, FontStyle.Bold);
            Anchor(rTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(.5f, .5f), Vector2.zero, new Vector2(-24, 0));
        }

        var ruleHeader = MakeText("RuleHdr", card, "RULES & SCORING", 14, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(ruleHeader.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -294), new Vector2(-32, 22));

        var rules = MakeText("Rules", card,
            "• Booth (75s): 9 enemies (3×3), forgiving aim, -4s hit penalty, +50 pts/s speed bonus.\n" +
            "• Competitive (150s): 15 enemies (3×5, 125 HP), tighter pts, no aim assist, -20 miss, -6s hit, 38% fakes!\n" +
            "• Final spawn of each lane wears ARMOR (crack helmet first with a headshot!)  •  Final 15s = 2× SURGE.",
            13, TextAnchor.UpperLeft, ColMuted, FontStyle.Normal);
        Anchor(rules.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -318), new Vector2(548, 72));

        var closeBtn = MakeActionButton("CloseControlsBtn", card, spAngledSym, ColBrass, ColIvory, out _);
        Anchor(closeBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(190, 46));
        closeBtn.onClick.AddListener(ToggleControls);
        var closeTxt = MakeText("CloseTxt", closeBtn.transform, "GOT IT  (C)", 16, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(closeTxt.rectTransform);
        controlsModal.SetActive(false);
    }

    void BuildFreeCamOverlay()
    {
        freeCamRoot = new GameObject("FreeCam Overlay", typeof(RectTransform));
        freeCamRoot.transform.SetParent(safeRoot, false);
        Stretch(freeCamRoot.GetComponent<RectTransform>());

        var bar = MakeImage("FreeCamBar", freeCamRoot.transform, spBorderBox, new Color(1, 1, 1, .88f));
        bar.type = Image.Type.Sliced;
        Anchor(bar.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(590, 44));
        var txt = MakeText("FreeInfo", bar.transform, "SPECTATOR FREE CAM  •  WASD Fly  •  Drag Mouse Look  •  Q/E Height  •  Shift Fast", 13, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(txt.rectTransform);

        var exitBtn = MakeActionButton("ExitFreeBtn", freeCamRoot.transform, spBorderBox, ColBrass, ColIvory, out _);
        Anchor(exitBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(150, 44));
        exitBtn.onClick.AddListener(() => game.ToggleFreeCam());
        var exitTxt = MakeText("ExitFreeTxt", exitBtn.transform, "EXIT  (V)", 14, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(exitTxt.rectTransform);
        freeCamRoot.SetActive(false);
    }

    void BuildScoreOverlay()
    {
        scoreRoot = new GameObject("Score Overlay", typeof(RectTransform), typeof(CanvasGroup));
        scoreCg = scoreRoot.GetComponent<CanvasGroup>();
        scoreRoot.transform.SetParent(safeRoot, false);
        Stretch(scoreRoot.GetComponent<RectTransform>());

        var dim = MakeImage("Dim", scoreRoot.transform, spRect, new Color(0f, 0f, 0f, .44f));
        Stretch(dim.rectTransform);

        var card = MakePanel("Score Card", scoreRoot.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(card, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(480, 514));

        scoreModeTxt = MakeText("ModeHeader", card, "ROUND COMPLETE  •  75s BOOTH", 14, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(scoreModeTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(-28, 22));

        scoreFinalTxt = MakeText("FinalScore", card, "0", 54, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(scoreFinalTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -38), new Vector2(-28, 62));

        scoreBreakdownTxt = MakeText("Breakdown", card, "", 13, TextAnchor.UpperCenter, new Color(.94f, .86f, .62f, 1f), FontStyle.Bold);
        Anchor(scoreBreakdownTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -104), new Vector2(-24, 34));

        var sTagLbl = MakeText("ScoreTagLbl", card, "YOUR TAG:", 12, TextAnchor.MiddleRight, ColBrass, FontStyle.Bold);
        Anchor(sTagLbl.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(1, 1), new Vector2(-10, -144), new Vector2(110, 28));
        scoreTagInput = MakeCallsignInput("ScoreTagInput", card, game.Callsign, val =>
        {
            game.SetCallsign(val, true);
            RefreshScoreRows(game.GetTopEntries(game.RoundDuration), rankBgs, rankTexts, game.LastScoreRank);
        });
        Anchor(scoreTagInput.GetComponent<RectTransform>(), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, 1), new Vector2(0, -144), new Vector2(92, 28));

        var lbTitle = MakeText("LBTitle", card, "LOCAL TOP 5", 12, TextAnchor.UpperCenter, ColMuted, FontStyle.Bold);
        Anchor(lbTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -182), new Vector2(-28, 20));

        for (int i = 0; i < 5; i++)
        {
            var rowBg = MakeImage("Row" + i, card, spRect, new Color(.14f, .18f, .22f, .88f));
            Anchor(rowBg.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -206 - i * 36), new Vector2(376, 30));
            var rowTxt = MakeText("Txt", rowBg.transform, "", 16, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
            Stretch(rowTxt.rectTransform);
            rankBgs[i] = rowBg;
            rankTexts[i] = rowTxt;
        }

        var replayBtn = MakeActionButton("ReplayBtn", card, spAngledLeft, ColBrass, ColIvory, out _);
        Anchor(replayBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(-8, 46), new Vector2(190, 56));
        replayBtn.onClick.AddListener(() =>
        {
            if (Mathf.RoundToInt(game.RoundDuration) == Mathf.RoundToInt(DontBite.BoothSeconds)) game.StartBooth();
            else game.StartCompetitive();
        });
        var replayTxt = MakeText("ReplayTxt", replayBtn.transform, "PLAY AGAIN", 16, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(replayTxt.rectTransform);

        var modesBtn = MakeActionButton("ModesBtn", card, spAngledRight, ColTeal, ColIvory, out _);
        Anchor(modesBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(8, 46), new Vector2(190, 56));
        modesBtn.onClick.AddListener(() => game.ReturnToAttract());
        var modesTxt = MakeText("ModesTxt", modesBtn.transform, "MODES", 16, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(modesTxt.rectTransform);

        scoreCountdownTxt = MakeText("AutoReset", card, "Returning in 10s", 12, TextAnchor.LowerCenter, ColMuted, FontStyle.Normal);
        Anchor(scoreCountdownTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(-40, 20));

        var autoTrack = MakeImage("AutoTrack", card, spRect, new Color(1, 1, 1, .12f));
        Anchor(autoTrack.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(360, 4));
        scoreAutoBar = MakeImage("AutoFill", autoTrack.transform, spRect, ColBrass);
        Stretch(scoreAutoBar.rectTransform);
        scoreAutoBar.rectTransform.pivot = new Vector2(0, .5f);
    }

    void CreateSlantedSegments(Transform parent, int count, bool leanRight, Vector2 start, float totalWidth, float height, Color fillColor, Image[] target)
    {
        float gap = 3.2f;
        float segW = (totalWidth - gap * (count - 1)) / count;
        var sp = leanRight ? spSlantSegLeft : spSlantSegRight;
        for (int i = 0; i < count; i++)
        {
            var bg = MakeImage("SegBg" + i, parent, sp, new Color(.05f, .06f, .08f, .72f));
            bg.raycastTarget = false;
            Anchor(bg.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(start.x + i * (segW + gap), start.y), new Vector2(segW + 4f, height));
            var fg = MakeImage("Seg" + i, bg.transform, sp, fillColor);
            fg.raycastTarget = false;
            Stretch(fg.rectTransform);
            target[i] = fg;
        }
    }

    RectTransform MakePanel(string name, Transform parent, Sprite sprite, Color fillColor, Color accentColor)
    {
        var img = MakeImage(name, parent, sprite, fillColor);
        img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        var accent = MakeImage("Accent", img.transform, spRect, accentColor);
        accent.raycastTarget = false;
        var ar = accent.rectTransform;
        ar.anchorMin = new Vector2(0, 1);
        ar.anchorMax = new Vector2(1, 1);
        ar.pivot = new Vector2(.5f, 1);
        ar.offsetMin = new Vector2(14, -3);
        ar.offsetMax = new Vector2(-14, 0);
        return img.rectTransform;
    }

    Button MakeActionButton(string name, Transform parent, Sprite sprite, Color bgColor, Color highlight, out Image bg)
    {
        bg = MakeImage(name, parent, sprite, bgColor);
        bg.type = Image.Type.Sliced;
        var btn = bg.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.Lerp(Color.white, highlight, .22f);
        colors.pressedColor = new Color(.78f, .78f, .78f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .06f;
        btn.colors = colors;
        return btn;
    }

    RectTransform MakeHoldPadButton(string name, Transform parent, string label, System.Action<bool> onHold)
    {
        var bg = MakeImage(name, parent, spBorderBox, new Color(1, 1, 1, .78f));
        bg.type = Image.Type.Sliced;
        var txt = MakeText("Lbl", bg.transform, label, 20, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(txt.rectTransform);
        var trigger = bg.gameObject.AddComponent<HoldTrigger>();
        trigger.Callback = onHold;
        return bg.rectTransform;
    }

    Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        var img = obj.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    Text MakeText(string name, Transform parent, string content, int size, TextAnchor align, Color color, FontStyle style)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        obj.transform.SetParent(parent, false);
        var t = obj.GetComponent<Text>();
        t.font = uiFont;
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var s = obj.GetComponent<Shadow>();
        s.effectColor = new Color(0, 0, 0, .72f);
        s.effectDistance = new Vector2(1.2f, -1.2f);
        return t;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    void ApplyResponsiveLayout(bool force)
    {
        bool portrait = Screen.width < Screen.height;
        if (!force && portrait == lastPortrait) return;
        lastPortrait = portrait;

        if (portrait)
        {
            scaler.matchWidthOrHeight = 0f;
            Anchor(playerPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -16), new Vector2(280, 68));
            Anchor(enemyPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -16), new Vector2(280, 68));
            Anchor(centerPanel, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(256, 54));
        }
        else
        {
            scaler.matchWidthOrHeight = .5f;
            Anchor(playerPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -16), new Vector2(316, 76));
            Anchor(enemyPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(316, 76));
            Anchor(centerPanel, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(246, 54));
        }

        bool showTouchPad = portrait || (Touchscreen.current != null && Keyboard.current == null);
        if (padRoot != null) padRoot.SetActive(showTouchPad);
        if (duckBtnRoot != null) duckBtnRoot.gameObject.SetActive(showTouchPad);
        if (desktopHintObj != null) desktopHintObj.SetActive(!portrait);
    }

    void RefreshStateVisibility(bool force)
    {
        var st = game.CurrentState;
        bool fc = game.IsFreeCam;
        bool bm = game.IsBoardMode;
        if (!force && st == lastState && fc == lastFreeCam && bm == lastBoardMode) return;
        lastState = st;
        lastFreeCam = fc;
        lastBoardMode = bm;

        if (boardRoot != null) { boardRoot.SetActive(bm && !fc); if (bm && !fc && boardCg != null) boardCg.alpha = 0f; }
        if (freeCamRoot != null) freeCamRoot.SetActive(fc);
        bool showA = !fc && !bm && st == DontBite.GameState.Attract;
        bool showP = !fc && !bm && st == DontBite.GameState.Play;
        bool showS = !fc && !bm && st == DontBite.GameState.Score;
        attractRoot.SetActive(showA);
        playRoot.SetActive(showP);
        scoreRoot.SetActive(showS);
        if (showA && attractCg != null) attractCg.alpha = 0f;
        if (showP && playCg != null) playCg.alpha = 0f;
        if (showS && scoreCg != null) scoreCg.alpha = 0f;

        if (fc || bm || st != DontBite.GameState.Play)
        {
            if (crosshairRoot != null) crosshairRoot.gameObject.SetActive(false);
            if (enemyWorldBar != null) enemyWorldBar.gameObject.SetActive(false);
            if (dangerTxt != null) dangerTxt.gameObject.SetActive(false);
            // Fade out any lingering hit/streak popups cleanly when the round ends!
            while (game.TryDequeuePopup(out _)) { }
            for (int i = 0; i < activePopups.Count; i++)
                activePopups[i].life = Mathf.Min(activePopups[i].life, activePopups[i].age + .35f);
        }

        if (bm)
        {
            RefreshScoreRows(game.GetTopEntries(DontBite.BoothSeconds), board75Bgs, board75Texts, 0);
            RefreshScoreRows(game.GetTopEntries(DontBite.CompetitiveSeconds), board150Bgs, board150Texts, 0);
        }

        if (st == DontBite.GameState.Attract)
        {
            var b75 = game.GetTopEntries(DontBite.BoothSeconds);
            var b150 = game.GetTopEntries(DontBite.CompetitiveSeconds);
            string s75 = b75.Count > 0 ? $"{b75[0].tag} {b75[0].score:N0}" : "—";
            string s150 = b150.Count > 0 ? $"{b150[0].tag} {b150[0].score:N0}" : "—";
            attractBestTxt.text = $"BEST  75s: {s75}   150s: {s150}";
            if (attractTagInput != null && !attractTagInput.isFocused)
                attractTagInput.SetTextWithoutNotify(game.Callsign);
        }
        else if (st == DontBite.GameState.Score)
        {
            bool isBooth = Mathf.RoundToInt(game.RoundDuration) == Mathf.RoundToInt(DontBite.BoothSeconds);
            string modeLabel = isBooth ? "75s BOOTH" : "150s COMPETITIVE";
            scoreModeTxt.text = game.ClearedAll ? $"ALL {game.TotalEnemies} CLEARED!  •  {modeLabel}" : $"TIME UP  •  {modeLabel}";
            scoreFinalTxt.text = game.Score.ToString("N0");
            if (game.ClearedAll)
                scoreBreakdownTxt.text = $"Elims: {game.BaseScore - game.StreakBonusTotal:N0}  •  Streak: +{game.StreakBonusTotal:N0} (Best {game.BestStreak})  •  Speed: +{game.SpeedBonus:N0}\nCleared in {game.ClearTime:0.0}s ({game.TimeLeft:0.0}s saved × {game.ActiveSpeedBonusPerSec} pts/s)";
            else
                scoreBreakdownTxt.text = $"Down: {game.EliminatedCount}/{game.TotalEnemies}  •  Streak Bonus: +{game.StreakBonusTotal:N0} (Best {game.BestStreak})\nTime expired — no speed bonus";

            if (scoreTagInput != null) scoreTagInput.SetTextWithoutNotify(game.Callsign);
            RefreshScoreRows(game.GetTopEntries(game.RoundDuration), rankBgs, rankTexts, game.LastScoreRank);
        }
    }

    void Update()
    {
        if (game == null || attractRoot == null || playRoot == null || playerSegs[0] == null || enemySegs[0] == null) return;

        var sa = Screen.safeArea;
        if (Screen.width > 0 && Screen.height > 0)
        {
            safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        }

        ApplyResponsiveLayout(false);
        RefreshStateVisibility(false);

        float dmg = Mathf.Clamp01(game.DamagePulse);
        float near = Mathf.Clamp01(game.NearMissPulse);
        float kill = Mathf.Clamp01(game.KillPulse);
        Color edgeCol = new Color(.95f, .44f, .10f, near * .30f);
        if (kill > near) edgeCol = new Color(1f, .80f, .24f, kill * .34f);
        if (dmg > Mathf.Max(near, kill)) edgeCol = new Color(.88f, .09f, .05f, dmg * .55f);
        damageEdge.color = edgeCol;

        var keys = Keyboard.current;
        bool typing = IsTypingCallsign;
        if (!typing && keys != null && (keys.cKey.wasPressedThisFrame || (controlsOpen && keys.escapeKey.wasPressedThisFrame)))
            ToggleControls();

        float dt = Time.unscaledDeltaTime;
        float fadeStep = 1f - Mathf.Exp(-10f * dt);
        if (attractCg != null && attractRoot.activeSelf) attractCg.alpha = Mathf.Lerp(attractCg.alpha, 1f, fadeStep);
        if (playCg != null && playRoot.activeSelf) playCg.alpha = Mathf.Lerp(playCg.alpha, 1f, fadeStep);
        if (scoreCg != null && scoreRoot.activeSelf) scoreCg.alpha = Mathf.Lerp(scoreCg.alpha, 1f, fadeStep);
        if (boardCg != null && boardRoot.activeSelf) boardCg.alpha = Mathf.Lerp(boardCg.alpha, 1f, fadeStep);
        // Always animate/fade active popups even after the round ends so text NEVER sticks on screen!
        for (int i = activePopups.Count - 1; i >= 0; i--)
        {
            var p = activePopups[i];
            p.age += dt;
            if (p.age >= p.life)
            {
                Destroy(p.txt.gameObject);
                activePopups.RemoveAt(i);
                continue;
            }
            float t = p.age / p.life;
            p.rt.anchoredPosition = p.pos + new Vector2(0f, t * 52f);
            p.txt.color = new Color(p.color.r, p.color.g, p.color.b, 1f - t * t);
        }

        if (game.IsFreeCam) return;
        if (game.IsBoardMode)
        {
            if (Time.unscaledTime >= nextBoardUiRefresh)
            {
                nextBoardUiRefresh = Time.unscaledTime + .5f;
                boardLiveTxt.text = $"NEXT UP: {game.Callsign}  •  PRESS B TO RETURN";
                RefreshScoreRows(game.GetTopEntries(DontBite.BoothSeconds), board75Bgs, board75Texts, 0);
                RefreshScoreRows(game.GetTopEntries(DontBite.CompetitiveSeconds), board150Bgs, board150Texts, 0);
            }
            return;
        }
        if (game.CurrentState == DontBite.GameState.Score)
        {
            // Pause auto-return countdown while player is typing their initials!
            if (scoreTagInput != null && scoreTagInput.isFocused)
            {
                scoreCountdownTxt.text = "Editing callsign… press Enter when done";
                return;
            }
            float rem = Mathf.Clamp01(1f - game.ScoreElapsed / 10f);
            scoreCountdownTxt.text = $"Returning to title in {Mathf.CeilToInt(10f - game.ScoreElapsed)}s";
            scoreAutoBar.rectTransform.localScale = new Vector3(rem, 1f, 1f);
            return;
        }
        if (game.CurrentState != DontBite.GameState.Play) return;

        // Slanted 10-segment health bars with animated damage-trail ghost fade
        float pTarget = Mathf.Clamp01(game.Health / 100f);
        float eTarget = Mathf.Clamp01(game.EnemyHealth / (float)game.ActiveEnemyMaxHp);
        pFillSmooth = Mathf.Lerp(pFillSmooth, pTarget, 1f - Mathf.Exp(-14f * dt));
        eFillSmooth = Mathf.Lerp(eFillSmooth, eTarget, 1f - Mathf.Exp(-14f * dt));
        pGhostSmooth = pGhostSmooth > pFillSmooth ? Mathf.MoveTowards(pGhostSmooth, pFillSmooth, dt * .48f) : pFillSmooth;
        eGhostSmooth = eGhostSmooth > eFillSmooth ? Mathf.MoveTowards(eGhostSmooth, eFillSmooth, dt * .48f) : eFillSmooth;

        Color pCol = pTarget > .5f ? ColGreen : (pTarget > .25f ? ColAmber : ColRed);
        for (int i = 0; i < playerSegs.Length; i++)
        {
            float segStart = i / 10f;
            float fillAmt = Mathf.Clamp01((pFillSmooth - segStart) * 10f);
            float ghostAmt = Mathf.Clamp01((pGhostSmooth - segStart) * 10f);
            playerSegs[i].color = fillAmt > .1f ? new Color(pCol.r, pCol.g, pCol.b, fillAmt) :
                (ghostAmt > .1f ? new Color(1f, .92f, .82f, ghostAmt * .65f) : new Color(0, 0, 0, 0));
        }
        playerValTxt.text = game.Health.ToString();

        for (int i = 0; i < enemySegs.Length; i++)
        {
            float segStart = i / 10f;
            float fillAmt = Mathf.Clamp01((eFillSmooth - segStart) * 10f);
            float ghostAmt = Mathf.Clamp01((eGhostSmooth - segStart) * 10f);
            enemySegs[i].color = fillAmt > .1f ? new Color(ColRed.r, ColRed.g, ColRed.b, fillAmt) :
                (ghostAmt > .1f ? new Color(1f, .85f, .72f, ghostAmt * .65f) : new Color(0, 0, 0, 0));
        }
        enemyValTxt.text = game.EnemyHealth.ToString();

        // Timer & Score cluster (flashes bright red + pops when time penalty hits!)
        int sec = Mathf.CeilToInt(game.TimeLeft);
        timerTxt.text = $"{sec / 60}:{sec % 60:00}";
        bool surge = game.IsFinalSurge;
        float tPen = Mathf.Clamp01(game.TimerPenaltyPulse);
        Color baseTimerCol = surge ? Color.Lerp(ColIvory, ColRed, Mathf.PingPong(Time.unscaledTime * 4f, 1f)) : ColIvory;
        timerTxt.color = Color.Lerp(baseTimerCol, new Color(1f, .24f, .18f, 1f), tPen);
        timerTxt.rectTransform.localScale = Vector3.one * (1f + tPen * .22f);
        scoreTxt.text = game.Score.ToString("N0");

        if (game.Streak > lastStreakSeen) multPop = 1f;
        lastStreakSeen = game.Streak;
        multPop = Mathf.MoveTowards(multPop, 0f, dt * 4f);
        multBg.rectTransform.localScale = Vector3.one * (1f + multPop * .18f);
        multTxt.text = game.Streak > 0 ? $"STREAK  x{game.BaseMultiplier}" : "STREAK  x1";
        multBg.color = game.IsStaggered ? ColRed : (game.Streak >= 3 ? new Color(.58f, .39f, .12f, .96f) : new Color(.19f, .24f, .28f, .92f));
        if (wavesTxt != null) wavesTxt.text = $"{game.EliminatedCount} / {game.TotalEnemies} DOWN";
        surgeBg.gameObject.SetActive(surge);

        // Ammo 6/6 & compact bullet pips
        ammoTxt.text = $"Ammo   {game.Ammo} / {game.MaxAmmo}";
        bool emptyAlert = game.Ammo == 0 && !game.IsReloading;
        ammoTxt.color = emptyAlert ? Color.Lerp(ColAmber, ColRed, Mathf.PingPong(Time.unscaledTime * 5f, 1f)) : ColIvory;
        for (int i = 0; i < bulletPips.Length; i++)
        {
            bool loaded = i < game.Ammo;
            bool filling = game.IsReloading && (i / (float)bulletPips.Length) <= game.ReloadProgress;
            bulletPips[i].color = loaded ? ColBrass : (filling ? new Color(.91f, .67f, .30f, .55f) : new Color(.35f, .38f, .40f, .26f));
        }

        // Status toast, diegetic duck/fire rhythm pill & fading hint
        statusTxt.text = game.StatusMessage;
        statusTxt.color = game.IsStaggered ? ColAmber : ColIvory;
        if (stancePillBg != null && stancePillTxt != null)
        {
            if (game.IsStaggered)
            {
                stancePillBg.color = new Color(.78f, .18f, .14f, .94f);
                stancePillTxt.text = "!  STAGGERED";
            }
            else if (game.IsDangerTelegraph && !game.IsDucking)
            {
                stancePillBg.color = Color.Lerp(ColRed, ColAmber, Mathf.PingPong(Time.unscaledTime * 10f, 1f));
                stancePillTxt.text = "▼  DUCK NOW!";
            }
            else if (game.IsDucking)
            {
                stancePillBg.color = new Color(.14f, .54f, .28f, .92f);
                stancePillTxt.text = "●  SAFE IN COVER";
            }
            else if (game.IsEnemyExposed)
            {
                stancePillBg.color = new Color(.84f, .54f, .14f, .94f);
                stancePillTxt.text = "▲  PEEKING — FIRE!";
            }
            else
            {
                stancePillBg.color = new Color(.16f, .24f, .30f, .86f);
                stancePillTxt.text = "▲  EXPOSED";
            }
        }
        float targetHintAlpha = game.HasFiredOnce ? .32f : 1f;
        hintGroup.alpha = Mathf.Lerp(hintGroup.alpha, targetHintAlpha, 1f - Mathf.Exp(-5f * dt));
        hintTxt.text = game.IsHolding ? "Release to fire!" : "Hold to duck, release to fire";

        // Reload button + circular progress ring
        if (game.IsReloading)
        {
            reloadRing.gameObject.SetActive(true);
            reloadRing.fillAmount = game.ReloadProgress;
            reloadLabel.rectTransform.anchoredPosition = new Vector2(18, 0);
            reloadLabel.text = $"{Mathf.RoundToInt(game.ReloadProgress * 100f)}%";
            reloadBtnBg.color = new Color(1f, .86f, .62f, 1f);
        }
        else
        {
            reloadRing.gameObject.SetActive(false);
            reloadLabel.rectTransform.anchoredPosition = Vector2.zero;
            reloadLabel.text = "Reload (R)";
            reloadBtnBg.color = emptyAlert ? Color.Lerp(Color.white, new Color(1f, .68f, .32f, 1f), Mathf.PingPong(Time.unscaledTime * 4f, 1f)) : Color.white;
        }

        // Zoom button state
        zoomLabel.text = game.IsZoomed ? "Zoom Out" : "Zoom (Z)";
        zoomBtnBg.color = game.IsZoomed ? new Color(.72f, .92f, 1f, 1f) : new Color(1f, 1f, 1f, .9f);

        // Mobile Duck/Peek button icon state
        if (duckBtnTxt != null)
        {
            duckBtnTxt.text = game.IsDucking ? "▲  PEEK" : "▼  HOLD DUCK";
            duckBtnBg.color = game.IsDucking ? new Color(.91f, .67f, .30f, .92f) : Color.white;
        }

        // Crosshair follows pointer in canvas space, hidden cleanly when ducked behind cover
        bool showCross = !game.IsDucking;
        crosshairRoot.gameObject.SetActive(showCross);
        if (showCross && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas.GetComponent<RectTransform>(), game.AimScreenPos, null, out Vector2 localAim))
        {
            Rect cr = canvas.GetComponent<RectTransform>().rect;
            crosshairRoot.anchoredPosition = new Vector2(localAim.x - cr.xMin, localAim.y - cr.yMin);
        }

        // Sharp X hit-marker (white body hit / bright red headshot crit)
        float hm = game.HitMarkerTimer;
        hitMarkerRoot.gameObject.SetActive(hm > .01f);
        if (hm > .01f)
        {
            Color hmCol = game.HitMarkerCrit ? new Color(1f, .24f, .18f, hm) : new Color(1f, 1f, 1f, hm);
            hitMarkerRoot.localScale = Vector3.one * (game.HitMarkerCrit ? 1.25f + (1f - hm) * .35f : 1f + (1f - hm) * .2f);
            for (int i = 0; i < 4; i++) hitMarkerTicks[i].color = hmCol;
        }

        // Overhead world-projected enemy health bar
        if (game.TryGetEnemyBarScreenPos(out Vector2 eSp) && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas.GetComponent<RectTransform>(), eSp, null, out Vector2 localE))
        {
            Rect cr = canvas.GetComponent<RectTransform>().rect;
            enemyWorldBar.gameObject.SetActive(true);
            enemyWorldBar.anchoredPosition = new Vector2(localE.x - cr.xMin, localE.y - cr.yMin);
            float eFrac = Mathf.Clamp01(game.EnemyHealth / (float)game.ActiveEnemyMaxHp);
            enemyWorldFill.fillAmount = eFrac;
            enemyWorldFill.color = eFrac > .5f ? ColGreen : ColRed;
            if (enemyArmorTxt != null) enemyArmorTxt.gameObject.SetActive(game.ActiveEnemyHasArmor);
            if (enemyChevronTxt != null)
            {
                bool danger = game.IsDangerTelegraph;
                enemyChevronTxt.text = danger ? "▼ !" : "▼";
                enemyChevronTxt.color = danger ? Color.Lerp(ColRed, ColAmber, Mathf.PingPong(Time.unscaledTime * 12f, 1f)) : ColBrass;
                enemyChevronTxt.rectTransform.anchoredPosition = new Vector2(0f, 5f + Mathf.Sin(Time.unscaledTime * 9f) * 3.5f);
            }
        }
        else enemyWorldBar.gameObject.SetActive(false);

        // Danger telegraph pulse right before enemy suppression shot
        bool warn = game.IsDangerTelegraph;
        dangerTxt.gameObject.SetActive(warn);
        if (warn)
        {
            dangerTxt.text = game.IsDucking ? "SAFE BEHIND COVER" : "INCOMING — DUCK!";
            dangerTxt.color = game.IsDucking ? ColGreen : Color.Lerp(ColRed, ColAmber, Mathf.PingPong(Time.unscaledTime * 10f, 1f));
        }

        // Spawn & animate floating HEADSHOT / +SCORE / RICOCHET popups
        var canvasRect = canvas.GetComponent<RectTransform>();
        while (game.TryDequeuePopup(out var ev))
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, ev.screenPos, null, out Vector2 lp))
            {
                var pTxt = MakeText("Popup", canvas.transform, ev.text, ev.text.Contains("HEAD") || ev.text.Contains("DOWN") ? 24 : 18, TextAnchor.MiddleCenter, ev.color, FontStyle.Bold);
                Anchor(pTxt.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f),
                    new Vector2(lp.x - canvasRect.rect.xMin, lp.y - canvasRect.rect.yMin), new Vector2(260, 34));
                activePopups.Add(new ActivePopup { txt = pTxt, rt = pTxt.rectTransform, pos = pTxt.rectTransform.anchoredPosition, age = 0f, life = .95f, color = ev.color });
            }
        }
    }

    sealed class HoldTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> Callback;
        public void OnPointerDown(PointerEventData eventData) => Callback?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => Callback?.Invoke(false);
        public void OnPointerExit(PointerEventData eventData) => Callback?.Invoke(false);
    }
}
