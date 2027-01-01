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

    // Gritty 1940s WWII olive-drab, distressed gunmetal, aged brass & muted oxblood palette
    static readonly Color ColGunmetal = new Color(.12f, .13f, .10f, .92f);
    static readonly Color ColGunmetalDark = new Color(.08f, .09f, .07f, .95f);
    static readonly Color ColSteel = new Color(.54f, .51f, .44f, .94f);
    static readonly Color ColBrass = new Color(.84f, .66f, .34f, 1f);
    static readonly Color ColTeal = new Color(.33f, .44f, .24f, 1f);
    static readonly Color ColOliveAccent = new Color(.56f, .70f, .36f, 1f);
    static readonly Color ColGreen = new Color(.45f, .58f, .30f, 1f);
    static readonly Color ColAmber = new Color(.86f, .64f, .24f, 1f);
    static readonly Color ColRed = new Color(.68f, .21f, .17f, 1f);
    static readonly Color ColIvory = new Color(.92f, .88f, .80f, 1f);
    static readonly Color ColMuted = new Color(.66f, .63f, .56f, .92f);

    // Procedural sprites
    Sprite spAngledLeft, spAngledRight, spAngledSym, spRect, spRing, spEdgeVignette;
    Sprite spTrapLeft, spTrapRight, spSlantSegLeft, spSlantSegRight, spBorderBox;
    readonly Sprite[] spRankBadges = new Sprite[10]; // 0=Pvt,1=Sgt,2=Lt,3=Maj,4=Col,5=1*,6=2*,7=3*,8=4*,9=5*

    // HUD roots & smooth transition groups
    GameObject attractRoot, playRoot, scoreRoot, padRoot, desktopHintObj, freeCamRoot, controlsModal, boardRoot;
    CanvasGroup attractCg, playCg, scoreCg, boardCg;
    Image damageEdge, stancePillBg;
    Text stancePillTxt;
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
    public bool IsAutoReturnPaused => pauseAutoReturn;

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
    // Support up to 3 simultaneous Whack-a-Mole overhead target bars/chevrons!
    sealed class EnemyBarSlot { public RectTransform root; public Image fill; public Text chevron; public Text armor; }
    readonly EnemyBarSlot[] enemyBars = new EnemyBarSlot[3];
    readonly List<DontBite.EnemyBarState> visibleBarBuffer = new List<DontBite.EnemyBarState>(4);
    RectTransform crosshairRoot, hitMarkerRoot, duckBtnRoot;
    readonly Image[] crosshairTicks = new Image[4];
    readonly Image[] hitMarkerTicks = new Image[4];
    Image duckBtnBg;
    Text duckBtnTxt, dangerTxt;
    float crossSpreadSmooth = 11f;
    sealed class ActivePopup { public Text txt; public RectTransform rt; public Vector2 pos; public float age, life; public Color color; }
    readonly List<ActivePopup> activePopups = new List<ActivePopup>();

    // Original WWII After-Action Field Report overlay (Hero Banner + 3-Column Bento: Combat Log tiles, Slanted Ratings, CO/Roster Top 10)
    Text scoreModeTxt, scoreFinalTxt, scoreRankLetterTxt, scoreRankTitleTxt, scoreTipTxt, scoreChampionPromptTxt;
    Image scoreRankBadgeImg, scoreRankStampBg;
    GameObject branchPickerRow;
    readonly Image[] branchBtnBgs = new Image[5];
    readonly Text[] branchBtnTexts = new Text[5];
    Text scoreChampionTagTxt, scoreChampionScoreTxt, scoreCountdownTxt, linkCopiedTxt;
    readonly Text[] statValTexts = new Text[6];
    readonly Text[] statSubTexts = new Text[6];
    readonly GameObject[] statBadges = new GameObject[6];
    Text statFooterTxt;
    readonly Text[] rankTexts = new Text[10];
    readonly Text[] rankTagTexts = new Text[10];
    readonly Text[] rankScoreTexts = new Text[10];
    readonly Image[] rankBgs = new Image[10];
    Text styleNameTxt, styleDescTxt;
    readonly Image[][] styleSegs = new Image[3][];
    readonly Text[] styleBarVals = new Text[3];
    Image scoreAutoBar;
    float linkCopiedTimer;
    bool pauseAutoReturn;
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
        for (int i = 0; i < 10; i++) spRankBadges[i] = MakeRankBadgeSprite(i);
    }

    static Sprite MakeRankBadgeSprite(int idx)
    {
        const int w = 288;
        const int h = 108;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];

        bool isStar = idx >= 5;
        bool isSpecial = idx == 9;
        Color32 boardBg = isSpecial ? new Color32(68, 56, 26, 255) : (isStar ? new Color32(54, 48, 28, 255) : new Color32(44, 52, 33, 255));
        Color32 borderCol = isStar ? new Color32(214, 168, 87, 255) : new Color32(143, 179, 92, 235);
        Color32 gold = new Color32(236, 192, 92, 255);
        Color32 goldEdge = new Color32(138, 102, 42, 255);
        Color32 silver = new Color32(226, 224, 214, 255);
        Color32 silverEdge = new Color32(102, 100, 94, 255);
        Color32 chev = new Color32(214, 178, 96, 255);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = (x < 4 || x >= w - 4 || y < 4 || y >= h - 4) ? borderCol : boardBg;

        void BlendPx(int x, int y, Color32 c)
        {
            if (x < 0 || x >= w || y < 0 || y >= h) return;
            px[y * w + x] = c;
        }

        Color32 LerpC(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32(
                (byte)Mathf.Lerp(a.r, b.r, t),
                (byte)Mathf.Lerp(a.g, b.g, t),
                (byte)Mathf.Lerp(a.b, b.b, t),
                255);
        }

        void FillStar(float cx, float cy, float outerR, float innerR, Color32 fill, Color32 edge)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > outerR + 1.5f) continue;
                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    float seg = Mathf.Repeat(ang, Mathf.PI * 0.4f);
                    float t = Mathf.Abs(seg - Mathf.PI * 0.2f) / (Mathf.PI * 0.2f);
                    float edgeR = Mathf.Lerp(innerR, outerR, t);
                    if (dist <= edgeR)
                        px[y * w + x] = dist > edgeR - 2.2f ? edge : fill;
                }
        }

        void FillRect(int x0, int y0, int x1, int y1, Color32 fill, Color32 edge)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
                    px[y * w + x] = (x <= x0 + 3 || x >= x1 - 3 || y <= y0 + 3 || y >= y1 - 3) ? edge : fill;
        }

        void FillChev(float tipX, float halfH, float slope, float thick, Color32 fill, Color32 edge)
        {
            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs(y - (h - 1) * 0.5f);
                if (dy > halfH) continue;
                float frontX = tipX - dy * slope;
                for (int x = 0; x < w; x++)
                    if (x <= frontX && x >= frontX - thick)
                        px[y * w + x] = (dy > halfH - 2.5f || x > frontX - 2.5f || x < frontX - thick + 2.5f) ? edge : fill;
            }
        }

        void FillBevelLobe(float ox, float oy, float angDeg, float len, float halfW, Color32 lightC, Color32 midC, Color32 darkC)
        {
            float rad = angDeg * Mathf.Deg2Rad;
            float ux = Mathf.Cos(rad), uy = Mathf.Sin(rad);
            float vx = -uy, vy = ux;
            int minX = Mathf.Max(0, Mathf.FloorToInt(ox - len - halfW));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(ox + len + halfW));
            int minY = Mathf.Max(0, Mathf.FloorToInt(oy - len - halfW));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(oy + len + halfW));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - ox, dy = y - oy;
                    float along = dx * ux + dy * uy;
                    if (along < 0f || along > len) continue;
                    float tn = along / len;
                    // Pointed oak-leaf teardrop profile (narrow base -> plump shoulder -> crisp tip)
                    float profile = Mathf.Pow(Mathf.Sin(tn * Mathf.PI), 0.72f) * (0.42f + 0.72f * Mathf.Sin(Mathf.Clamp01(tn * 1.15f) * Mathf.PI * 0.5f));
                    float maxPerp = halfW * profile;
                    float perp = dx * vx + dy * vy;
                    float ap = Mathf.Abs(perp);
                    if (ap > maxPerp) continue;
                    float side = perp / Mathf.Max(maxPerp, 0.001f);
                    // Metallic center vein crease: bright side vs deep shadow side
                    Color32 col = side < 0f ? LerpC(midC, lightC, -side * 0.85f) : LerpC(midC, darkC, side * 0.85f);
                    if (ap < 1.3f) col = darkC; // Sharp center vein line
                    else if (ap > maxPerp - 1.6f) col = darkC; // Crisp rim outline
                    px[y * w + x] = col;
                }
        }

        void FillCapsule(float ax, float ay, float bx, float by, float r, Color32 fill, Color32 edge)
        {
            float abx = bx - ax, aby = by - ay;
            float ab2 = Mathf.Max(abx * abx + aby * aby, 0.0001f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 2));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float t = Mathf.Clamp01(((x - ax) * abx + (y - ay) * aby) / ab2);
                    float d = Mathf.Sqrt((x - (ax + abx * t)) * (x - (ax + abx * t)) + (y - (ay + aby * t)) * (y - (ay + aby * t)));
                    if (d <= r) px[y * w + x] = d > r - 1.7f ? edge : fill;
                }
        }

        switch (idx)
        {
            case 0: // Private — 1 chevron
                FillChev(162f, 36f, 0.9f, 22f, chev, goldEdge);
                break;
            case 1: // Sergeant — 3 chevrons
                FillChev(204f, 36f, 0.9f, 19f, chev, goldEdge);
                FillChev(165f, 36f, 0.9f, 19f, chev, goldEdge);
                FillChev(126f, 36f, 0.9f, 19f, chev, goldEdge);
                break;
            case 2: // Lieutenant — 1 gold bar
                FillRect(128, 16, 160, 92, gold, goldEdge);
                break;
            case 3: // Major (O-4) — exact 7-lobe 3D-beveled Gold Oak Leaf + flared stem
            {
                Color32 oakHi = new Color32(250, 224, 128, 255);
                Color32 oakMid = new Color32(212, 166, 62, 255);
                Color32 oakDark = new Color32(106, 74, 22, 255);
                float cx = 144f, cy = 48f;
                // Curved flared bottom stem (note Unity Texture2D y=0 is bottom!)
                FillCapsule(cx, cy - 2f, cx - 2f, 14f, 6.5f, oakMid, oakDark);
                FillCapsule(cx - 8f, 13f, cx + 6f, 13f, 2.8f, oakMid, oakDark);
                // 7 radiating ribbed scalloped oak lobes matching the U.S. Major insignia
                float[] angles = { 90f, 136f, 44f, 178f, 2f, 224f, -44f };
                float[] lens = { 46f, 41f, 41f, 39f, 39f, 30f, 30f };
                float[] widths = { 13.5f, 12f, 12f, 11.5f, 11.5f, 10f, 10f };
                for (int l = 6; l >= 0; l--)
                    FillBevelLobe(cx, cy, angles[l], lens[l], widths[l], oakHi, oakMid, oakDark);
                // Subtle center hub tie
                for (int y = (int)cy - 3; y <= (int)cy + 3; y++)
                    for (int x = (int)cx - 3; x <= (int)cx + 3; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= 9f)
                            BlendPx(x, y, oakDark);
                break;
            }
            case 4: // Colonel (O-6) — exact Silver Spread Eagle, U.S. Shield, Feathered Wings & Branch/Arrows
            {
                Color32 sHi = new Color32(244, 242, 236, 255);
                Color32 sMid = new Color32(186, 184, 176, 255);
                Color32 sDark = new Color32(76, 74, 68, 255);
                float cx = 144f;

                // Horizontal olive branch & arrows bar clutched under talons (y=24)
                FillCapsule(cx - 64f, 24f, cx + 64f, 24f, 3.2f, sMid, sDark);
                // Arrowheads on left & olive leaves on right
                for (int k = 0; k < 4; k++)
                {
                    FillCapsule(cx - 56f + k * 9f, 24f, cx - 64f + k * 9f, 29f, 2.2f, sHi, sDark);
                    FillCapsule(cx - 56f + k * 9f, 24f, cx - 64f + k * 9f, 19f, 2.2f, sDark, sDark);
                    FillCapsule(cx + 26f + k * 10f, 24f, cx + 33f + k * 10f, 29f, 2.4f, sHi, sDark);
                    FillCapsule(cx + 26f + k * 10f, 24f, cx + 33f + k * 10f, 19f, 2.4f, sMid, sDark);
                }

                // Fanned tail feathers
                for (int f = -2; f <= 2; f++)
                    FillBevelLobe(cx + f * 3.5f, 38f, -90f + f * 12f, 22f, 5.2f, sHi, sMid, sDark);

                // Layered swept-up feathered eagle wings (left & right mirrored!)
                for (int side = -1; side <= 1; side += 2)
                {
                    // Stepped primary & secondary feather rows (bottom shortest -> top widest)
                    float[] fAngles = { 8f, 18f, 28f, 40f, 54f, 68f };
                    float[] fLens = { 82f, 74f, 64f, 54f, 45f, 36f };
                    float[] fStartY = { 76f, 68f, 60f, 52f, 46f, 42f };
                    for (int k = 0; k < fAngles.Length; k++)
                    {
                        float a = side > 0 ? fAngles[k] : (180f - fAngles[k]);
                        FillBevelLobe(cx + side * 14f, fStartY[k], a, fLens[k], 7.5f - k * 0.45f, sHi, sMid, sDark);
                    }
                    // Thick upper wing shoulder ridge
                    FillCapsule(cx + side * 14f, 68f, cx + side * 88f, 88f, 6.2f, sHi, sDark);
                    // Feathered legs / talons gripping bar
                    FillCapsule(cx + side * 14f, 42f, cx + side * 20f, 25f, 5.0f, sMid, sDark);
                }

                // Eagle head (profile facing right) & hooked beak
                FillCapsule(cx - 2f, 76f, cx + 2f, 88f, 8.2f, sHi, sDark);
                FillCapsule(cx + 3f, 90f, cx + 14f, 88f, 4.0f, sHi, sDark);
                FillCapsule(cx + 12f, 88f, cx + 15f, 83f, 2.0f, sMid, sDark);

                // Iconic U.S. Breast Shield (top chief + vertical stripes)
                for (int y = 36; y <= 70; y++)
                {
                    float hw = y >= 48 ? 16f : 16f * Mathf.Sqrt(Mathf.Clamp01((y - 34f) / 14f));
                    for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                    {
                        bool edge = x <= cx - hw + 1.8f || x >= cx + hw - 1.8f || y >= 68 || y <= 37;
                        if (edge) BlendPx(x, y, sDark);
                        else if (y >= 59) BlendPx(x, y, sMid);
                        else BlendPx(x, y, ((x - (int)cx + 100) / 4) % 2 == 0 ? sHi : sDark);
                    }
                }
                break;
            }
            case 5: // Brigadier General — 1 star
                FillStar(144f, 54f, 31f, 12.5f, silver, silverEdge);
                break;
            case 6: // Major General — 2 stars
                FillStar(99f, 54f, 28f, 11.5f, silver, silverEdge);
                FillStar(189f, 54f, 28f, 11.5f, silver, silverEdge);
                break;
            case 7: // Lieutenant General — 3 stars
                FillStar(72f, 54f, 26f, 10.5f, silver, silverEdge);
                FillStar(144f, 54f, 26f, 10.5f, silver, silverEdge);
                FillStar(216f, 54f, 26f, 10.5f, silver, silverEdge);
                break;
            case 8: // 4-Star General / Admiral — 4 stars
                FillStar(45f, 54f, 25f, 10f, gold, goldEdge);
                FillStar(111f, 54f, 25f, 10f, gold, goldEdge);
                FillStar(177f, 54f, 25f, 10f, gold, goldEdge);
                FillStar(243f, 54f, 25f, 10f, gold, goldEdge);
                break;
            default: // 5-Star Special — 5 stars in pentagon circle!
                for (int s = 0; s < 5; s++)
                {
                    float a = Mathf.PI * 0.5f + s * (Mathf.PI * 2f / 5f);
                    FillStar(144f + Mathf.Cos(a) * 29f, 54f + Mathf.Sin(a) * 29f, 16f, 6.6f, gold, goldEdge);
                }
                break;
        }

        tex.SetPixels32(px);
        tex.Apply();
        return MakeSprite(tex, Vector4.zero);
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
                if (isEdge) px[y * w + x] = new Color32(158, 146, 118, 240);
                else
                {
                    float g = Mathf.PerlinNoise(x * 0.19f, y * 0.23f) * 14f - 7f;
                    byte r = (byte)Mathf.Clamp(34 + ny * 18 + g, 16, 72);
                    byte gr = (byte)Mathf.Clamp(37 + ny * 18 + g, 18, 76);
                    byte b = (byte)Mathf.Clamp(28 + ny * 14 + g, 14, 62);
                    px[y * w + x] = new Color32(r, gr, b, 224);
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
                if (isEdge) px[y * w + x] = new Color32(170, 156, 126, 232);
                else
                {
                    float g = Mathf.PerlinNoise(x * 0.21f + 3f, y * 0.25f) * 12f - 6f;
                    byte cr = (byte)Mathf.Clamp(28 + g, 12, 54);
                    byte cg = (byte)Mathf.Clamp(30 + g, 14, 58);
                    byte cb = (byte)Mathf.Clamp(22 + g, 10, 44);
                    px[y * w + x] = new Color32(cr, cg, cb, 214);
                }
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

        // Pool of 3 overhead world-projected enemy micro health bars for simultaneous Whack-a-Mole pops!
        for (int b = 0; b < 3; b++)
        {
            var ewbTrack = MakeImage("EnemyWorldBar_" + b, cObj.transform, spRect, new Color(.08f, .09f, .07f, .88f));
            ewbTrack.raycastTarget = false;
            var root = ewbTrack.rectTransform;
            Anchor(root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f), Vector2.zero, new Vector2(74, 8));
            var fill = MakeImage("Fill", root, spRect, ColGreen);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            Stretch(fill.rectTransform);
            var chev = MakeText("TargetChevron", root, "▼", 20, TextAnchor.LowerCenter, ColBrass, FontStyle.Bold);
            Anchor(chev.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(34, 24));
            var arm = MakeText("ArmorTag", root, "ARMOR", 10, TextAnchor.MiddleCenter, new Color(.90f, .80f, .52f, 1f), FontStyle.Bold);
            Anchor(arm.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(0, -2), new Vector2(68, 14));
            arm.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            enemyBars[b] = new EnemyBarSlot { root = root, fill = fill, chevron = chev, armor = arm };
        }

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

        // Clean in-round Restart button tucked right beneath Enemy Health (safe on both 960x600 & mobile!)
        var restartBtn = MakeActionButton("RestartBtn", playRoot.transform, spBorderBox, new Color(1, 1, 1, .90f), ColBrass, out _);
        Anchor(restartBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -98), new Vector2(104, 30));
        restartBtn.onClick.AddListener(() =>
        {
            for (int i = activePopups.Count - 1; i >= 0; i--)
                if (activePopups[i].txt != null) Destroy(activePopups[i].txt.gameObject);
            activePopups.Clear();
            game.RestartRound();
        });
        var restartTxt = MakeText("RestartTxt", restartBtn.transform, "RESTART", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(restartTxt.rectTransform);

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

        var boardBtn = MakeActionButton("BoardBtn", navPill.transform, spRect, new Color(.33f, .44f, .24f, .38f), ColOliveAccent, out _);
        Anchor(boardBtn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(266, 0), new Vector2(110, 32));
        boardBtn.onClick.AddListener(() => game.ToggleBoardMode());
        var boardTxt = MakeText("BoardTxt", boardBtn.transform, "BOARD  [B]", 12, TextAnchor.MiddleCenter, new Color(.70f, .92f, .98f, 1f), FontStyle.Bold);
        Stretch(boardTxt.rectTransform);

        var bestPanel = MakePanel("BestBadge", attractRoot.transform, spAngledRight, ColGunmetal, ColBrass);
        Anchor(bestPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -16), new Vector2(288, 52));
        attractBestTxt = MakeText("BestTxt", bestPanel, "BEST  75s: -   150s: -", 13, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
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
            var rBg = MakeImage("B75_" + i, p75, spRect, new Color(.14f, .16f, .13f, .88f));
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
            var rBg = MakeImage("B150_" + i, p150, spRect, new Color(.14f, .16f, .13f, .88f));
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

        var tip = MakeText("BoardTip", boardRoot.transform, "Built-in Booth Leaderboard  •  Saves Top 5 locally for both modes", 12, TextAnchor.LowerCenter, ColMuted, FontStyle.Normal);
        Anchor(tip.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(-40, 20));
        boardRoot.SetActive(false);
    }

    void RefreshScoreRows(List<DontBite.ScoreEntry> entries, Image[] bgs, Text[] texts, int highlightRank)
    {
        for (int i = 0; i < texts.Length; i++)
        {
            bool has = entries != null && i < entries.Count;
            bool isCurrent = has && i == highlightRank;
            bgs[i].color = isCurrent ? new Color(.84f, .66f, .34f, .26f) : new Color(.14f, .16f, .14f, .86f);
            texts[i].color = isCurrent ? ColBrass : (has ? ColIvory : ColMuted);
            texts[i].text = has ? $"#{i + 1}    {entries[i].tag,-3}    {entries[i].score:N0} PTS" : $"#{i + 1}    ---    0";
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
            "B   —   In-Game Booth Leaderboard  (75s Booth & 150s Competitive Top 5)",
            "Mobile / Touch   —   Hold Duck button, tap enemies to fire, tap Reload"
        };
        for (int i = 0; i < rows.Length; i++)
        {
            var rBg = MakeImage("CRow" + i, card, spRect, new Color(.14f, .16f, .13f, .86f));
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

        var dim = MakeImage("Dim", scoreRoot.transform, spRect, new Color(.05f, .06f, .04f, .84f));
        Stretch(dim.rectTransform);

        var wrap = new GameObject("DossierWrap", typeof(RectTransform)).GetComponent<RectTransform>();
        wrap.SetParent(scoreRoot.transform, false);
        Anchor(wrap, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1120, 620));

        // ================= TOP HERO STRIP: Rank Stamp + Final Score + Callsign + Field Archetype =================
        var hero = MakePanel("HeroBanner", wrap, spAngledSym, new Color(.11f, .12f, .09f, .96f), ColBrass);
        Anchor(hero, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 128));

        var topAccent = MakeImage("TopAccent", hero, spRect, ColBrass);
        Anchor(topAccent.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 4));

        // Rank Medallion Stamp (clean bold S/A/B/C/D/E letter as before)
        var stamp = MakePanel("RankStamp", hero, spBorderBox, new Color(.22f, .28f, .16f, .96f), ColOliveAccent);
        Anchor(stamp, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(20, -2), new Vector2(82, 82));
        scoreRankStampBg = stamp.GetComponent<Image>();
        scoreRankLetterTxt = MakeText("RankLetter", stamp, "S", 40, TextAnchor.MiddleCenter, ColBrass, FontStyle.Bold);
        Stretch(scoreRankLetterTxt.rectTransform);

        scoreModeTxt = MakeText("OutcomeHeader", hero, "OPERATION CLEARED  •  BOOTH 1:15", 12, TextAnchor.UpperLeft, ColOliveAccent, FontStyle.Bold);
        Anchor(scoreModeTxt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(118, -28), new Vector2(270, 20));
        scoreRankTitleTxt = MakeText("RankTitle", hero, "GENERAL", 21, TextAnchor.MiddleLeft, ColIvory, FontStyle.Bold);
        scoreRankTitleTxt.resizeTextForBestFit = true;
        scoreRankTitleTxt.resizeTextMinSize = 11;
        scoreRankTitleTxt.resizeTextMaxSize = 21;
        Anchor(scoreRankTitleTxt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(118, -50), new Vector2(166, 32));

        // Rectangular military shoulder badge right beside the rank name
        scoreRankBadgeImg = MakeImage("ShoulderBadge", hero, spRankBadges[0], Color.white);
        scoreRankBadgeImg.preserveAspect = true;
        scoreRankBadgeImg.raycastTarget = false;
        Anchor(scoreRankBadgeImg.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(288, -52), new Vector2(78, 29));
        scoreChampionPromptTxt = MakeText("ChampPrompt", hero, "NEW LEADER — SIGN CALLSIGN", 11, TextAnchor.LowerLeft, ColBrass, FontStyle.Bold);
        Anchor(scoreChampionPromptTxt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(118, -80), new Vector2(250, 16));

        // 5-Branch Selector Strip (ONLY visible at 4-Star 25,000+ / 5-Star 30,000+! Fits cleanly inside hero left bay)
        branchPickerRow = new GameObject("BranchPickerRow", typeof(RectTransform));
        branchPickerRow.transform.SetParent(hero, false);
        Anchor(branchPickerRow.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(118, 6), new Vector2(252, 22));
        string[] brShort = { "ARMY", "NAVY", "USCG", "USSF", "USAF" };
        for (int b = 0; b < 5; b++)
        {
            string brName = DontBite.ServiceBranches[b];
            var btn = MakeActionButton("BrBtn_" + b, branchPickerRow.transform, spRect, new Color(.18f, .21f, .14f, .95f), ColBrass, out var bBg);
            Anchor(btn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(b * 51f, 0), new Vector2(48f, 20f));
            var bt = MakeText("BT", btn.transform, brShort[b], 9, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
            Stretch(bt.rectTransform);
            branchBtnBgs[b] = bBg;
            branchBtnTexts[b] = bt;
            btn.onClick.AddListener(() =>
            {
                game.SetServiceBranch(brName);
                scoreRankTitleTxt.text = game.RankTitle.ToUpperInvariant();
                RefreshBranchPickerUI();
            });
        }
        branchPickerRow.SetActive(false);

        // Center Score + Inline Callsign Save
        var heroDivL = MakeImage("HDivL", hero, spRect, new Color(1, 1, 1, .10f));
        Anchor(heroDivL.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(378, -2), new Vector2(1, 86));

        scoreFinalTxt = MakeText("FinalScore", hero, "0", 54, TextAnchor.MiddleLeft, ColBrass, FontStyle.Bold);
        Anchor(scoreFinalTxt.rectTransform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(398, -2), new Vector2(210, 74));

        scoreTagInput = MakeCallsignInput("ScoreTagInput", hero, game.Callsign, val =>
        {
            game.SetCallsign(val, true);
            RefreshDebriefTopTen();
        });
        Anchor(scoreTagInput.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(616, 12), new Vector2(88, 38));

        var saveBtn = MakeActionButton("SaveScoreBtn", hero, spBorderBox, ColBrass, ColIvory, out _);
        Anchor(saveBtn.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(616, -28), new Vector2(88, 30));
        saveBtn.onClick.AddListener(() =>
        {
            game.SetCallsign(scoreTagInput != null ? scoreTagInput.text : game.Callsign, true);
            RefreshDebriefTopTen();
            linkCopiedTxt.text = "CALLSIGN SAVED";
            linkCopiedTimer = 2.4f;
        });
        var saveTxt = MakeText("SaveTxt", saveBtn.transform, "SAVE", 12, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(saveTxt.rectTransform);

        // Right Field Archetype Stamp
        var heroDivR = MakeImage("HDivR", hero, spRect, new Color(1, 1, 1, .10f));
        Anchor(heroDivR.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), new Vector2(-370, -2), new Vector2(1, 86));

        var archEye = MakeText("ArchEye", hero, "WAR-HERO DESIGNATION", 11, TextAnchor.UpperRight, ColMuted, FontStyle.Bold);
        Anchor(archEye.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -26), new Vector2(320, 18));
        styleNameTxt = MakeText("StyleName", hero, "MAID OF ORLEANS", 26, TextAnchor.MiddleRight, ColOliveAccent, FontStyle.Bold);
        styleNameTxt.resizeTextForBestFit = true;
        styleNameTxt.resizeTextMinSize = 16;
        styleNameTxt.resizeTextMaxSize = 26;
        Anchor(styleNameTxt.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -48), new Vector2(332, 34));
        styleDescTxt = MakeText("StyleDesc", hero, "Joan of Arc • France, 1429", 12, TextAnchor.LowerRight, ColIvory, FontStyle.Normal);
        Anchor(styleDescTxt.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -84), new Vector2(332, 22));

        // ================= BOTTOM 3-COLUMN BENTO GRID =================
        float gridY = -144f;
        float gridH = 472f;

        // CARD 1 (Left): COMBAT LOG — 2x3 stamped metric tiles + footer + field note
        var logCard = MakeImage("CombatLogCard", wrap, spBorderBox, new Color(.10f, .11f, .08f, .95f));
        logCard.type = Image.Type.Sliced;
        Anchor(logCard.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, gridY), new Vector2(436, gridH));

        var logHdr = MakeText("LogHdr", logCard.transform, "COMBAT LOG", 14, TextAnchor.UpperLeft, ColBrass, FontStyle.Bold);
        Anchor(logHdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(-40, 22));

        string[] tileTitles = { "ACCURACY", "HEADSHOTS", "REACTION", "MAX COMBO", "HITS TAKEN", "STREAK BANK" };
        for (int i = 0; i < 6; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float tx = 18f + col * 204f;
            float ty = -46f - row * 94f;
            var tile = MakeImage("Tile" + i, logCard.transform, spBorderBox, new Color(.15f, .17f, .12f, .94f));
            tile.type = Image.Type.Sliced;
            Anchor(tile.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(tx, ty), new Vector2(194, 84));

            var tLbl = MakeText("TLbl", tile.transform, tileTitles[i], 10, TextAnchor.UpperLeft, ColMuted, FontStyle.Bold);
            Anchor(tLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(-60, 16));

            var badge = MakeImage("BestPill", tile.transform, spRect, new Color(.84f, .66f, .34f, .28f));
            Anchor(badge.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(46, 16));
            var bTxt = MakeText("BT", badge.transform, "BEST", 9, TextAnchor.MiddleCenter, ColBrass, FontStyle.Bold);
            Stretch(bTxt.rectTransform);
            badge.gameObject.SetActive(false);
            statBadges[i] = badge.gameObject;

            var tVal = MakeText("TVal", tile.transform, "-", 26, TextAnchor.MiddleLeft, ColIvory, FontStyle.Bold);
            Anchor(tVal.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(12, -2), new Vector2(-24, 34));
            statValTexts[i] = tVal;

            var tSub = MakeText("TSub", tile.transform, "", 11, TextAnchor.LowerLeft, ColOliveAccent, FontStyle.Normal);
            Anchor(tSub.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 8), new Vector2(-24, 16));
            statSubTexts[i] = tSub;
        }

        statFooterTxt = MakeText("FooterStats", logCard.transform, "TARGETS: 0 / 9   •   ARMOR CRACKED: 0", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Anchor(statFooterTxt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -334), new Vector2(-36, 26));

        var noteBox = MakeImage("FieldNote", logCard.transform, spBorderBox, new Color(.18f, .21f, .14f, .92f));
        noteBox.type = Image.Type.Sliced;
        Anchor(noteBox.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(400, 84));
        var noteLbl = MakeText("NoteLbl", noteBox.transform, "AFTER-ACTION NOTE", 10, TextAnchor.UpperLeft, ColOliveAccent, FontStyle.Bold);
        Anchor(noteLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(14, -10), new Vector2(-28, 16));
        scoreTipTxt = MakeText("TipTxt", noteBox.transform, "", 13, TextAnchor.MiddleLeft, ColIvory, FontStyle.Normal);
        Anchor(scoreTipTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(0, -8), new Vector2(-28, -26));

        // CARD 2 (Middle): FIELD RATINGS (10-seg slanted bars matching gameplay HUD!) + Stacked Orders
        var midCard = MakeImage("RatingsCard", wrap, spBorderBox, new Color(.10f, .11f, .08f, .95f));
        midCard.type = Image.Type.Sliced;
        Anchor(midCard.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(452, gridY), new Vector2(312, gridH));

        var ratHdr = MakeText("RatHdr", midCard.transform, "FIELD RATINGS", 14, TextAnchor.UpperLeft, ColBrass, FontStyle.Bold);
        Anchor(ratHdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(-40, 22));

        string[] rLabels = { "AIM", "SPEED", "NERVE" };
        for (int i = 0; i < 3; i++)
        {
            float ry = -56f - i * 62f;
            var rLbl = MakeText("RLbl" + i, midCard.transform, rLabels[i], 12, TextAnchor.UpperLeft, ColIvory, FontStyle.Bold);
            Anchor(rLbl.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, ry), new Vector2(120, 18));
            var rVal = MakeText("RVal" + i, midCard.transform, "0", 14, TextAnchor.UpperRight, ColOliveAccent, FontStyle.Bold);
            Anchor(rVal.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, ry), new Vector2(60, 18));
            styleBarVals[i] = rVal;

            styleSegs[i] = new Image[10];
            var holder = new GameObject("SegHolder" + i, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(midCard.transform, false);
            Anchor(holder, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, ry - 22), new Vector2(-40, 24));
            CreateSlantedSegments(holder, 10, true, new Vector2(0, 0), 268f, 20f, ColOliveAccent, styleSegs[i]);
        }

        var midDiv = MakeImage("MidDiv", midCard.transform, spRect, new Color(1, 1, 1, .10f));
        Anchor(midDiv.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -248), new Vector2(-40, 1));

        // Vertical action button stack
        var replayBtn = MakeActionButton("ReplayBtn", midCard.transform, spAngledSym, ColBrass, ColIvory, out _);
        Anchor(replayBtn.GetComponent<RectTransform>(), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -268), new Vector2(272, 48));
        replayBtn.onClick.AddListener(() =>
        {
            if (Mathf.RoundToInt(game.RoundDuration) == Mathf.RoundToInt(DontBite.BoothSeconds)) game.StartBooth();
            else game.StartCompetitive();
        });
        var replayTxt = MakeText("ReplayTxt", replayBtn.transform, "DEPLOY AGAIN", 16, TextAnchor.MiddleCenter, ColGunmetalDark, FontStyle.Bold);
        Stretch(replayTxt.rectTransform);

        var titleBtn = MakeActionButton("ModesBtn", midCard.transform, spBorderBox, new Color(.17f, .20f, .14f, .96f), ColSteel, out _);
        Anchor(titleBtn.GetComponent<RectTransform>(), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -326), new Vector2(272, 42));
        titleBtn.onClick.AddListener(() => game.ReturnToAttract());
        var titleTxt = MakeText("ModesTxt", titleBtn.transform, "BASE / MODES", 14, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(titleTxt.rectTransform);

        var chalBtn = MakeActionButton("ChallengeBtn", midCard.transform, spBorderBox, new Color(.22f, .28f, .16f, .96f), ColOliveAccent, out _);
        Anchor(chalBtn.GetComponent<RectTransform>(), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -378), new Vector2(272, 40));
        chalBtn.onClick.AddListener(() =>
        {
            game.CopyChallengeText();
            pauseAutoReturn = true;
            linkCopiedTxt.text = "CHALLENGE LINK COPIED";
            linkCopiedTimer = 3.2f;
        });
        var chalTxt = MakeText("ChalTxt", chalBtn.transform, "CHALLENGE YOUR COMRADE", 12, TextAnchor.MiddleCenter, ColIvory, FontStyle.Bold);
        Stretch(chalTxt.rectTransform);

        linkCopiedTxt = MakeText("CopiedTxt", midCard.transform, "", 11, TextAnchor.MiddleCenter, ColOliveAccent, FontStyle.Bold);
        Anchor(linkCopiedTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(-24, 16));

        scoreCountdownTxt = MakeText("AutoReset", midCard.transform, "Title in 25s", 11, TextAnchor.MiddleCenter, ColMuted, FontStyle.Normal);
        Anchor(scoreCountdownTxt.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(-24, 16));
        var autoTrack = MakeImage("AutoTrack", midCard.transform, spRect, new Color(1, 1, 1, .12f));
        Anchor(autoTrack.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(268, 3));
        scoreAutoBar = MakeImage("AutoFill", autoTrack.transform, spRect, ColBrass);
        Stretch(scoreAutoBar.rectTransform);
        scoreAutoBar.rectTransform.pivot = new Vector2(0, .5f);

        // CARD 3 (Right): UNIT ROSTER — Featured #1 CO Banner + Rows #2-#10
        var rosterCard = MakeImage("RosterCard", wrap, spBorderBox, new Color(.10f, .11f, .08f, .95f));
        rosterCard.type = Image.Type.Sliced;
        Anchor(rosterCard.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, gridY), new Vector2(340, gridH));

        var rosHdr = MakeText("RosHdr", rosterCard.transform, "UNIT ROSTER  •  TOP 10", 14, TextAnchor.UpperLeft, ColBrass, FontStyle.Bold);
        Anchor(rosHdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(-40, 22));

        // Featured #1 Leader Banner
        var coBanner = MakePanel("LeaderBanner", rosterCard.transform, spBorderBox, new Color(.24f, .21f, .12f, .96f), ColBrass);
        Anchor(coBanner, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -48), new Vector2(304, 58));
        var coLbl = MakeText("COLbl", coBanner, "#1  SQUAD LEADER", 10, TextAnchor.UpperLeft, ColBrass, FontStyle.Bold);
        Anchor(coLbl.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(-24, 14));
        scoreChampionTagTxt = MakeText("COTag", coBanner, "---", 22, TextAnchor.LowerLeft, ColIvory, FontStyle.Bold);
        Anchor(scoreChampionTagTxt.rectTransform, new Vector2(0, 0), new Vector2(.5f, 1), new Vector2(0, 0), new Vector2(12, 8), new Vector2(0, -24));
        scoreChampionScoreTxt = MakeText("COScore", coBanner, "0", 22, TextAnchor.LowerRight, ColBrass, FontStyle.Bold);
        Anchor(scoreChampionScoreTxt.rectTransform, new Vector2(.5f, 0), new Vector2(1, 1), new Vector2(1, 0), new Vector2(-12, 8), new Vector2(0, -24));
        rankBgs[0] = coBanner.GetComponent<Image>();
        rankTexts[0] = coLbl;
        rankTagTexts[0] = scoreChampionTagTxt;
        rankScoreTexts[0] = scoreChampionScoreTxt;

        // Rows #2 through #10
        for (int i = 1; i < 10; i++)
        {
            float ry = -118f - (i - 1) * 37f;
            var rowBg = MakeImage("Row" + i, rosterCard.transform, spRect, new Color(.14f, .16f, .12f, .55f));
            Anchor(rowBg.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, ry), new Vector2(-36, 31));

            var numTxt = MakeText("Num", rowBg.transform, "#" + (i + 1), 12, TextAnchor.MiddleLeft, ColMuted, FontStyle.Bold);
            Anchor(numTxt.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(36, 0));

            var tagTxt = MakeText("Tag", rowBg.transform, "---", 14, TextAnchor.MiddleLeft, ColIvory, FontStyle.Bold);
            Anchor(tagTxt.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(52, 0), new Vector2(90, 0));

            var scTxt = MakeText("Score", rowBg.transform, "0", 14, TextAnchor.MiddleRight, ColIvory, FontStyle.Bold);
            Anchor(scTxt.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-10, 0), new Vector2(120, 0));

            rankBgs[i] = rowBg;
            rankTexts[i] = numTxt;
            rankTagTexts[i] = tagTxt;
            rankScoreTexts[i] = scTxt;
        }
    }

    void RefreshDebriefTopTen()
    {
        var entries = game.GetTopEntries(game.RoundDuration);
        int highlight = game.LastScoreRank;

        bool hasLeader = entries != null && entries.Count > 0;
        scoreChampionTagTxt.text = hasLeader ? entries[0].tag : "---";
        scoreChampionScoreTxt.text = hasLeader ? entries[0].score.ToString("N0") : "0";
        scoreChampionTagTxt.color = highlight == 0 ? ColBrass : (hasLeader ? ColIvory : ColMuted);

        for (int i = 1; i < 10; i++)
        {
            bool has = entries != null && i < entries.Count;
            bool isCur = has && i == highlight;
            rankBgs[i].color = isCur ? new Color(.84f, .66f, .34f, .28f) : new Color(.14f, .16f, .12f, .55f);
            rankTexts[i].color = isCur ? ColBrass : ColMuted;
            rankTagTexts[i].color = isCur ? ColBrass : (has ? ColIvory : ColMuted);
            rankScoreTexts[i].color = isCur ? ColBrass : (has ? ColIvory : ColMuted);
            rankTagTexts[i].text = has ? entries[i].tag : "---";
            rankScoreTexts[i].text = has ? entries[i].score.ToString("N0") : "0";
        }
    }

    void RefreshBranchPickerUI()
    {
        for (int b = 0; b < 5; b++)
        {
            bool active = game.ServiceBranch == DontBite.ServiceBranches[b];
            branchBtnBgs[b].color = active ? ColBrass : new Color(.18f, .21f, .14f, .95f);
            branchBtnTexts[b].color = active ? ColGunmetalDark : ColIvory;
        }
    }

    void SetStatTile(int idx, string bigVal, string subVal, bool isRecord)
    {
        statValTexts[idx].text = bigVal;
        statSubTexts[idx].text = subVal;
        statBadges[idx].SetActive(isRecord);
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
            for (int b = 0; b < enemyBars.Length; b++)
                if (enemyBars[b] != null && enemyBars[b].root != null) enemyBars[b].root.gameObject.SetActive(false);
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
            string s75 = b75.Count > 0 ? $"{b75[0].tag} {b75[0].score:N0}" : "-";
            string s150 = b150.Count > 0 ? $"{b150[0].tag} {b150[0].score:N0}" : "-";
            attractBestTxt.text = $"BEST  75s: {s75}   150s: {s150}";
            if (attractTagInput != null && !attractTagInput.isFocused)
                attractTagInput.SetTextWithoutNotify(game.Callsign);
        }
        else if (st == DontBite.GameState.Score)
        {
            pauseAutoReturn = false;
            linkCopiedTimer = 0f;
            if (linkCopiedTxt != null) linkCopiedTxt.text = "";
            bool isBooth = Mathf.RoundToInt(game.RoundDuration) == Mathf.RoundToInt(DontBite.BoothSeconds);
            string modeLabel = isBooth ? "BOOTH 1:15" : "COMPETITIVE 2:30";
            scoreModeTxt.text = game.ClearedAll ? $"OPERATION CLEARED  •  {modeLabel}" : $"TIME EXPIRED  •  {modeLabel}";
            scoreFinalTxt.text = game.Score.ToString("N0");
            scoreRankLetterTxt.text = game.RankLetter;
            scoreRankTitleTxt.text = game.RankTitle.ToUpperInvariant();
            if (scoreRankBadgeImg != null)
            {
                int ri = Mathf.Clamp(game.RankBadgeIndex, 0, spRankBadges.Length - 1);
                scoreRankBadgeImg.sprite = spRankBadges[ri];
                scoreRankStampBg.color = ri >= 8 ? new Color(.30f, .25f, .11f, .96f) : (ri >= 5 ? new Color(.25f, .23f, .13f, .96f) : new Color(.22f, .28f, .16f, .96f));
            }
            if (branchPickerRow != null)
            {
                branchPickerRow.SetActive(game.CanChooseServiceBranch);
                if (game.CanChooseServiceBranch) RefreshBranchPickerUI();
            }
            scoreTipTxt.text = game.CoachingTip;

            string accVal = game.ShotsFired > 0 ? $"{game.AccuracyPct}%" : "0%";
            string accSub = $"{game.ShotsHit} of {game.ShotsFired} shots";
            string rtVal = game.AvgReaction > 0f ? $"{game.AvgReaction:0.00}s" : "--";
            string rtSub = game.BestReaction > 0f ? $"best {game.BestReaction:0.00}s" : "no hits yet";
            string comboVal = game.BestStreak > 0 ? $"{game.BestStreak}x" : "0x";
            string hitsSub = game.HitsTaken > 0 ? $"-{Mathf.RoundToInt(game.TimeLostToHits)}s lost" : "untouched";
            string sbVal = game.StreakBonusTotal > 0 ? $"+{game.StreakBonusTotal:N0}" : "0";
            string sbSub = game.StreakBonusTotal > 0 ? "kept to end" : "broken";

            SetStatTile(0, accVal, accSub, game.RecAccuracy);
            SetStatTile(1, game.Headshots.ToString(), "critical hits", game.RecHeadshots);
            SetStatTile(2, rtVal, rtSub, game.RecReaction);
            SetStatTile(3, comboVal, "in a row", game.RecCombo);
            SetStatTile(4, game.HitsTaken.ToString(), hitsSub, false);
            SetStatTile(5, sbVal, sbSub, false);
            statFooterTxt.text = $"TARGETS: {game.EliminatedCount} / {game.TotalEnemies}   •   ARMOR CRACKED: {game.ArmorCracked}";

            scoreChampionPromptTxt.text = game.IsNewChampion
                ? "NEW LEADER — SIGN CALLSIGN"
                : "SAVE CALLSIGN TO ROSTER";
            if (scoreTagInput != null) scoreTagInput.SetTextWithoutNotify(game.Callsign);
            RefreshDebriefTopTen();

            styleNameTxt.text = game.PlayStyleName.ToUpperInvariant();
            styleDescTxt.text = game.PlayStyleDesc;
            int[] bars = { game.StyleAim, game.StyleSpeed, game.StyleNerve };
            for (int i = 0; i < 3; i++)
            {
                styleBarVals[i].text = bars[i].ToString();
                int filled = Mathf.RoundToInt(bars[i] / 10f);
                for (int s = 0; s < 10; s++)
                {
                    styleSegs[i][s].color = s < filled
                        ? (bars[i] >= 80 ? ColBrass : ColOliveAccent)
                        : new Color(1, 1, 1, .08f);
                }
            }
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
        // Subtle gritty mud/soot edge vignette during suppression & hits
        Color edgeCol = new Color(.48f, .32f, .18f, near * .38f);
        if (kill > near) edgeCol = new Color(.84f, .64f, .26f, kill * .34f);
        if (dmg > Mathf.Max(near, kill)) edgeCol = new Color(.56f, .10f, .07f, dmg * .62f);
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
            if (linkCopiedTimer > 0f)
            {
                linkCopiedTimer -= dt;
                if (linkCopiedTimer <= 0f && linkCopiedTxt != null) linkCopiedTxt.text = "";
            }
            // Pause auto-return countdown while player is typing or sharing a challenge link!
            if ((scoreTagInput != null && scoreTagInput.isFocused) || pauseAutoReturn)
            {
                scoreCountdownTxt.text = pauseAutoReturn ? "Ready — click Play again or Title" : "Editing initials… press Enter when done";
                return;
            }
            float maxWait = 25f;
            float rem = Mathf.Clamp01(1f - game.ScoreElapsed / maxWait);
            scoreCountdownTxt.text = $"Title screen in {Mathf.CeilToInt(maxWait - game.ScoreElapsed)}s";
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
        zoomBtnBg.color = game.IsZoomed ? new Color(.82f, .90f, .70f, 1f) : new Color(1f, 1f, 1f, .9f);

        // Mobile Duck/Peek button icon state
        if (duckBtnTxt != null)
        {
            duckBtnTxt.text = game.IsDucking ? "▲  PEEK" : "▼  HOLD DUCK";
            duckBtnBg.color = game.IsDucking ? new Color(.91f, .67f, .30f, .92f) : Color.white;
        }

        // Dynamic 1940s crosshair (expands on move/suppression, tightens on Zoom Z, flashes on impact!)
        bool showCross = !game.IsDucking;
        crosshairRoot.gameObject.SetActive(showCross);
        if (showCross && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas.GetComponent<RectTransform>(), game.AimScreenPos, null, out Vector2 localAim))
        {
            Rect cr = canvas.GetComponent<RectTransform>().rect;
            crosshairRoot.anchoredPosition = new Vector2(localAim.x - cr.xMin, localAim.y - cr.yMin);

            float targetSpread = 11f;
            if (game.IsZoomed) targetSpread = 6.5f;
            else
            {
                targetSpread += game.MoveSpeedNormalized * 7.5f;
                if (game.IsDangerTelegraph) targetSpread += 5.5f;
                if (game.IsStaggered || game.DamagePulse > .05f) targetSpread += 9f * Mathf.Max(game.DamagePulse, game.IsStaggered ? 1f : 0f);
            }
            crossSpreadSmooth = Mathf.Lerp(crossSpreadSmooth, targetSpread, 1f - Mathf.Exp(-14f * dt));
            Vector2[] dDirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            Color tkCol = game.HitMarkerTimer > .05f
                ? (game.HitMarkerCrit ? new Color(.95f, .28f, .20f, .96f) : ColBrass)
                : (game.IsDangerTelegraph ? Color.Lerp(ColIvory, ColAmber, Mathf.PingPong(Time.unscaledTime * 10f, 1f)) : new Color(ColIvory.r, ColIvory.g, ColIvory.b, .90f));
            for (int i = 0; i < 4; i++)
            {
                crosshairTicks[i].rectTransform.anchoredPosition = dDirs[i] * crossSpreadSmooth;
                crosshairTicks[i].color = tkCol;
            }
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

        // Overhead world-projected enemy bars for EVERY currently popped lane (up to 3 simultaneously!)
        game.GetVisibleEnemyStates(visibleBarBuffer);
        Rect barCr = canvas.GetComponent<RectTransform>().rect;
        for (int b = 0; b < enemyBars.Length; b++)
        {
            var slot = enemyBars[b];
            if (b < visibleBarBuffer.Count && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.GetComponent<RectTransform>(), visibleBarBuffer[b].screenPos, null, out Vector2 localE))
            {
                var info = visibleBarBuffer[b];
                slot.root.gameObject.SetActive(true);
                slot.root.anchoredPosition = new Vector2(localE.x - barCr.xMin, localE.y - barCr.yMin);
                slot.fill.fillAmount = info.hpFrac;
                slot.fill.color = info.isFake ? ColMuted : (info.hpFrac > .5f ? ColGreen : ColRed);
                slot.armor.gameObject.SetActive(info.hasArmor && !info.isFake);
                slot.chevron.text = info.isDanger ? "▼ !" : (info.isFake ? "•" : "▼");
                slot.chevron.color = info.isDanger
                    ? Color.Lerp(ColRed, ColAmber, Mathf.PingPong(Time.unscaledTime * 12f, 1f))
                    : (info.isFake ? ColMuted : ColBrass);
                slot.chevron.rectTransform.anchoredPosition = new Vector2(0f, 5f + Mathf.Sin(Time.unscaledTime * 9f + b * 1.4f) * 3.5f);
            }
            else
            {
                slot.root.gameObject.SetActive(false);
            }
        }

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
