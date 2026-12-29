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

    // HUD roots
    GameObject attractRoot, playRoot, scoreRoot, padRoot, desktopHintObj;
    Image damageEdge;

    // Top health bars (10 slanted parallelogram segments matching reference)
    RectTransform playerPanel, enemyPanel, centerPanel;
    readonly Image[] playerSegs = new Image[10];
    readonly Image[] enemySegs = new Image[10];
    Text playerValTxt, enemyValTxt;
    float pFillSmooth = 1f, pGhostSmooth = 1f, eFillSmooth = 1f, eGhostSmooth = 1f;

    // Top-center compact timer/score cluster
    Text timerTxt, scoreTxt, multTxt, surgeTxt, attractBestTxt;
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
    Text scoreModeTxt, scoreFinalTxt, scoreCountdownTxt;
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
        enemyWorldBar.gameObject.SetActive(false);

        // Danger telegraph label right under top-center timer
        dangerTxt = MakeText("DangerTxt", cObj.transform, "INCOMING — DUCK!", 20, TextAnchor.MiddleCenter, new Color(1f, .30f, .22f, 1f), FontStyle.Bold);
        Anchor(dangerTxt.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -104), new Vector2(280, 30));
        dangerTxt.gameObject.SetActive(false);

        BuildPlayHud();
        BuildAttractOverlay();
        BuildScoreOverlay();
    }

    void BuildPlayHud()
    {
        playRoot = new GameObject("Play HUD", typeof(RectTransform));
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
        Anchor(multBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -5), new Vector2(90, 19));
        multTxt = MakeText("Multiplier", multBg.transform, "STREAK x1", 10, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(multTxt.rectTransform);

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

        // Bottom-Center: Status toast + clean dark pill "Hold to duck, release to fire"
        var statusBg = MakeImage("StatusBg", playRoot.transform, spBorderBox, new Color(1, 1, 1, .86f));
        statusBg.type = Image.Type.Sliced;
        Anchor(statusBg.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 70), new Vector2(310, 28));
        statusTxt = MakeText("StatusTxt", statusBg.transform, "", 13, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(statusTxt.rectTransform);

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
        var legend = MakeText("LegendTxt", desktopHintObj.transform, "A/D Move • W Peek • S Duck • Space/Click Fire • Z Zoom • R Reload", 10, TextAnchor.MiddleCenter, ColMuted, FontStyle.Normal);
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
        attractRoot = new GameObject("Attract Overlay", typeof(RectTransform));
        attractRoot.transform.SetParent(safeRoot, false);
        Stretch(attractRoot.GetComponent<RectTransform>());

        var bestPanel = MakePanel("BestBadge", attractRoot.transform, spAngledRight, ColGunmetal, ColBrass);
        Anchor(bestPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(226, 50));
        attractBestTxt = MakeText("BestTxt", bestPanel, "BEST  75s: —   150s: —", 13, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(attractBestTxt.rectTransform);

        var dock = MakePanel("Attract Dock", attractRoot.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(dock, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 20), new Vector2(560, 174));

        var title = MakeText("Title", dock, "DON'T BITE", 38, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(-24, 48));

        var sub = MakeText("Subtitle", dock, "Hold to duck  •  Release on a full peek  •  6-round mag", 15, TextAnchor.UpperCenter, ColMuted, FontStyle.Bold);
        Anchor(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -64), new Vector2(-28, 24));

        var boothBtn = MakeActionButton("BoothBtn", dock, spAngledLeft, ColBrass, ColIvory, out _);
        Anchor(boothBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(-10, 18), new Vector2(246, 64));
        boothBtn.onClick.AddListener(() => game.StartBooth());
        var boothTxt = MakeText("BoothTxt", boothBtn.transform, "BOOTH MODE  •  1:15", 17, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(boothTxt.rectTransform);

        var compBtn = MakeActionButton("CompBtn", dock, spAngledRight, ColTeal, ColIvory, out _);
        Anchor(compBtn.GetComponent<RectTransform>(), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(10, 18), new Vector2(246, 64));
        compBtn.onClick.AddListener(() => game.StartCompetitive());
        var compTxt = MakeText("CompTxt", compBtn.transform, "COMPETITIVE  •  2:30", 17, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(compTxt.rectTransform);
    }

    void BuildScoreOverlay()
    {
        scoreRoot = new GameObject("Score Overlay", typeof(RectTransform));
        scoreRoot.transform.SetParent(safeRoot, false);
        Stretch(scoreRoot.GetComponent<RectTransform>());

        var dim = MakeImage("Dim", scoreRoot.transform, spRect, new Color(0f, 0f, 0f, .44f));
        Stretch(dim.rectTransform);

        var card = MakePanel("Score Card", scoreRoot.transform, spAngledSym, ColGunmetalDark, ColBrass);
        Anchor(card, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(460, 446));

        scoreModeTxt = MakeText("ModeHeader", card, "ROUND COMPLETE  •  75s BOOTH", 14, TextAnchor.UpperCenter, ColBrass, FontStyle.Bold);
        Anchor(scoreModeTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -18), new Vector2(-28, 24));

        scoreFinalTxt = MakeText("FinalScore", card, "0", 56, TextAnchor.UpperCenter, ColIvory, FontStyle.Bold);
        Anchor(scoreFinalTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -42), new Vector2(-28, 68));

        var lbTitle = MakeText("LBTitle", card, "LOCAL TOP 5", 13, TextAnchor.UpperCenter, ColMuted, FontStyle.Bold);
        Anchor(lbTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -118), new Vector2(-28, 20));

        for (int i = 0; i < 5; i++)
        {
            var rowBg = MakeImage("Row" + i, card, spRect, new Color(.14f, .18f, .22f, .88f));
            Anchor(rowBg.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -142 - i * 36), new Vector2(360, 30));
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
        if (!force && st == lastState) return;
        lastState = st;

        attractRoot.SetActive(st == DontBite.GameState.Attract);
        playRoot.SetActive(st == DontBite.GameState.Play);
        scoreRoot.SetActive(st == DontBite.GameState.Score);

        if (st != DontBite.GameState.Play)
        {
            if (crosshairRoot != null) crosshairRoot.gameObject.SetActive(false);
            if (enemyWorldBar != null) enemyWorldBar.gameObject.SetActive(false);
            if (dangerTxt != null) dangerTxt.gameObject.SetActive(false);
        }

        if (st == DontBite.GameState.Attract)
        {
            var b75 = game.GetTopScores(DontBite.BoothSeconds);
            var b150 = game.GetTopScores(DontBite.CompetitiveSeconds);
            string s75 = b75.Count > 0 ? b75[0].ToString() : "—";
            string s150 = b150.Count > 0 ? b150[0].ToString() : "—";
            attractBestTxt.text = $"BEST   75s: {s75}   150s: {s150}";
        }
        else if (st == DontBite.GameState.Score)
        {
            bool isBooth = Mathf.RoundToInt(game.RoundDuration) == Mathf.RoundToInt(DontBite.BoothSeconds);
            scoreModeTxt.text = isBooth ? "ROUND COMPLETE  •  75s BOOTH" : "ROUND COMPLETE  •  150s COMPETITIVE";
            scoreFinalTxt.text = game.Score.ToString("N0");

            List<int> scores = game.GetTopScores(game.RoundDuration);
            for (int i = 0; i < 5; i++)
            {
                bool has = i < scores.Count;
                bool isCurrent = has && i == game.LastScoreRank;
                rankBgs[i].color = isCurrent ? new Color(.91f, .67f, .30f, .28f) : new Color(.14f, .18f, .22f, .86f);
                rankTexts[i].color = isCurrent ? ColBrass : (has ? ColIvory : ColMuted);
                rankTexts[i].text = has ? $"#{i + 1}     {scores[i]:N0} PTS" : $"#{i + 1}     —";
            }
        }
    }

    void Update()
    {
        if (game == null) return;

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
        damageEdge.color = Color.Lerp(
            new Color(.95f, .44f, .10f, near * .30f),
            new Color(.88f, .09f, .05f, dmg * .55f),
            dmg > near ? 1f : 0f);

        if (game.CurrentState == DontBite.GameState.Score)
        {
            float rem = Mathf.Clamp01(1f - game.ScoreElapsed / 10f);
            scoreCountdownTxt.text = $"Returning to title in {Mathf.CeilToInt(10f - game.ScoreElapsed)}s";
            scoreAutoBar.rectTransform.localScale = new Vector3(rem, 1f, 1f);
            return;
        }
        if (game.CurrentState != DontBite.GameState.Play) return;

        float dt = Time.unscaledDeltaTime;

        // Slanted 10-segment health bars with animated damage-trail ghost fade
        float pTarget = Mathf.Clamp01(game.Health / 100f);
        float eTarget = Mathf.Clamp01(game.EnemyHealth / 100f);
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

        // Timer & Score cluster
        int sec = Mathf.CeilToInt(game.TimeLeft);
        timerTxt.text = $"{sec / 60}:{sec % 60:00}";
        bool surge = game.IsFinalSurge;
        timerTxt.color = surge ? Color.Lerp(ColIvory, ColRed, Mathf.PingPong(Time.unscaledTime * 4f, 1f)) : ColIvory;
        scoreTxt.text = game.Score.ToString("N0");

        if (game.Streak > lastStreakSeen) multPop = 1f;
        lastStreakSeen = game.Streak;
        multPop = Mathf.MoveTowards(multPop, 0f, dt * 4f);
        multBg.rectTransform.localScale = Vector3.one * (1f + multPop * .18f);
        multTxt.text = game.Streak > 0 ? $"STREAK  x{game.BaseMultiplier}" : "STREAK  x1";
        multBg.color = game.IsStaggered ? ColRed : (game.Streak >= 3 ? new Color(.58f, .39f, .12f, .96f) : new Color(.19f, .24f, .28f, .92f));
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

        // Status toast & fading "Hold to duck, release to fire" prompt
        statusTxt.text = game.StatusMessage;
        statusTxt.color = game.IsStaggered ? ColAmber : ColIvory;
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
            float eFrac = Mathf.Clamp01(game.EnemyHealth / 100f);
            enemyWorldFill.fillAmount = eFrac;
            enemyWorldFill.color = eFrac > .5f ? ColGreen : ColRed;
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
    }

    sealed class HoldTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> Callback;
        public void OnPointerDown(PointerEventData eventData) => Callback?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => Callback?.Invoke(false);
        public void OnPointerExit(PointerEventData eventData) => Callback?.Invoke(false);
    }
}
