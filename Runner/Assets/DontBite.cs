using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;


public partial class DontBite : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartBeach()
    {
        if ((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name is "SampleScene" or "CoastalFront")
            && !FindAnyObjectByType<DontBite>())
            new GameObject("Dont Bite").AddComponent<DontBite>();
    }

    public enum GameState { Attract, Play, Score }
    public const float BoothSeconds = 75f;
    public const float CompetitiveSeconds = 150f;
    public const int MagazineSize = 6;
    public const int SpawnsPerEnemy = 3;
    public const int TotalWaveEnemies = 9;
    public const int SpeedBonusPerSecond = 50;
    public const float HitTimePenaltySeconds = 4f;
    const float ReloadSeconds = 1.25f;

    [System.Serializable]
    public class ScoreEntry
    {
        public string tag = "P01";
        public int score;
        public float seconds;
    }

    [System.Serializable]
    class Board
    {
        public List<int> scores = new List<int>();
        public List<ScoreEntry> entries = new List<ScoreEntry>();
    }

    [System.Serializable]
    class BoothPayload
    {
        public string state;
        public string callsign;
        public float duration;
        public float timeLeft;
        public int score;
        public int streak;
        public int eliminated;
        public List<ScoreEntry> top75;
        public List<ScoreEntry> top150;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void BoothPublishState(string json);
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int BoothIsBoardMode();
#else
    static void BoothPublishState(string json) { }
    static int BoothIsBoardMode() => 0;
#endif

    sealed class SoldierRig
    {
        public Transform root, rightHand, leftHand, weapon, muzzle;
        public Transform hips, spine, leftUpLeg, leftLeg, leftFoot, rightUpLeg, rightLeg, rightFoot;
        public Vector3 gripOffset;
        public bool isBritish;
        public bool hasAppliedStride;
        public Vector3 prevHipsDelta;
        public Quaternion prevSpineD = Quaternion.identity, prevLUpD = Quaternion.identity, prevRUpD = Quaternion.identity;
        public Quaternion prevLLegD = Quaternion.identity, prevRLegD = Quaternion.identity, prevLFootD = Quaternion.identity, prevRFootD = Quaternion.identity;
    }

    sealed class SkirmishBot
    {
        public bool allied;
        public Transform root;
        public Animator animator;
        public SoldierRig rig;
        public string animState = "";
        public Vector3 basePos;
        public Vector3 targetPos;
        public float baseYaw;
        public float nextActionAt;
        public float shootUntil;
        public bool peeking;
    }

    sealed class AmbientTracer
    {
        public Transform tf;
        public Vector3 from, to;
        public float progress;
        public bool active;
    }

    sealed class EnemyUnit
    {
        public string label;
        public Transform root;
        public Transform shoulders;
        public Transform glint;
        public Animator animator;
        public SoldierRig rig;
        public Transform headBone;
        public Transform headCollider;
        public Transform muzzle;
        public string animState = "";
        public float shootLockUntil;
        public Vector3 hidePos;     // Behind cover playing Crouch clip -> ZERO clipping
        public Vector3 peekPos;     // Exposed over/beside cover playing Aim/Shoot clip
        public float hideYaw;
        public int hp = 100;
        public int spawnsLeft = SpawnsPerEnemy; // 3 in Booth / 5 in Competitive
        public bool hasArmor;                   // Armored helmet on final spawn of each lane!
        public float aimBlend;
        public bool alive = true;
        public float respawnAt;
    }

    // Keeps collider types from being stripped in WebGL builds.
    [UnityEngine.Scripting.Preserve] BoxCollider keepBox;
    [UnityEngine.Scripting.Preserve] SphereCollider keepSphere;

    GameState state = GameState.Attract;
    Transform gun, flash, incomingTracer, playerTracer;
    Camera cam;
    Transform me;
    Animator playerAnimator;
    SoldierRig playerRig;
    Transform playerMuzzle;
    bool usingRealPlayer;
    string playerAnimState = "";
    float playerShootLockUntil;
    float move, lift, recoilKick, shakeAmt, nearMissFlash;
    float playerMoveVel, playerStridePhase;
    int lastMoveDir;
    bool freeCamActive, boardMode;
    float freeCamYaw, freeCamPitch, nextBoothSyncAt;
    Vector3 freeCamPos = new Vector3(-8f, 4.2f, -6f);
    GameState stateBeforeFreeCam = GameState.Attract;
    string currentCallsign = "P01";
    int lastSavedEntryRank = -1;
    float lastSavedDuration = BoothSeconds;
    readonly List<SkirmishBot> skirmishBots = new List<SkirmishBot>();
    readonly List<AmbientTracer> skirmishTracers = new List<AmbientTracer>();
    readonly List<Transform> tracers = new List<Transform>();
    readonly List<EnemyUnit> enemies = new List<EnemyUnit>();
    readonly List<Transform> impactPuffs = new List<Transform>();
    readonly List<float> impactAges = new List<float>();
    int activeEnemyIdx;
    int turnCursor;

    bool zoom, zoomToggle;
    readonly bool[] virtualPad = new bool[4];
    bool virtualDuck;
    FrontAudio sfx;
    FrontHud hud;

    float left, duration, peekStart, peekEnd, reloadEnd, stateTime, flashEnd, staggerEnd, damageFlash, timerPenaltyFlash;
    float hitMarkerTimer, incomingProgress = -1f, playerTracerProgress = -1f, killFlash, hitStopTimer;
    bool hitMarkerCrit, glintPlayedThisPeek, enemyShotThisPeek;
    Vector3 incomingFrom, incomingTo, playerTracerFrom, playerTracerTo;
    int score, baseScore, streakBonusTotal, bestStreak, speedBonus, eliminatedCount, streak, health, enemyHealth, ammo, lastRank = -1;
    bool fake, holding, hasFiredOnce, clearedAll;
    float clearTime;
    string message = "";
    Vector2 aimScreenPos;

    public struct PopupEvent { public string text; public Color color; public Vector2 screenPos; }
    readonly Queue<PopupEvent> popupQueue = new Queue<PopupEvent>();

    // Read-only HUD state surface
    public GameState CurrentState => state;
    public float TimeLeft => left;
    public float RoundDuration => duration;
    public int Score => score;
    public int BaseScore => baseScore;
    public int StreakBonusTotal => streakBonusTotal;
    public int BestStreak => bestStreak;
    public int SpeedBonus => speedBonus;
    public int EliminatedCount => eliminatedCount;
    public int SpawnsForMode => IsCompetitive ? 5 : SpawnsPerEnemy;
    public int TotalEnemies => enemies.Count > 0 ? enemies.Count * SpawnsForMode : (IsCompetitive ? 15 : TotalWaveEnemies);
    public bool IsCompetitive => Mathf.RoundToInt(duration) == Mathf.RoundToInt(CompetitiveSeconds);
    public int ActiveSpeedBonusPerSec => IsCompetitive ? 30 : SpeedBonusPerSecond;
    public int ActiveHitPenalty => IsCompetitive ? 6 : Mathf.RoundToInt(HitTimePenaltySeconds);
    public int ActiveEnemyMaxHp => IsCompetitive ? 125 : 100;
    public bool ClearedAll => clearedAll;
    public float ClearTime => clearTime;
    public int Streak => streak;
    public int BaseMultiplier => Mathf.Clamp(Mathf.Max(1, streak), 1, IsCompetitive ? 3 : 5);
    public bool IsFinalSurge => state == GameState.Play && left <= 15f && left > 0f;
    public int Health => health;
    public int EnemyHealth => ActiveEnemy != null ? ActiveEnemy.hp : enemyHealth;
    public int Ammo => ammo;
    public int MaxAmmo => MagazineSize;
    public bool IsReloading => reloadEnd > 0f;
    public float ReloadProgress => reloadEnd > 0f ? Mathf.Clamp01(1f - (reloadEnd - Time.time) / ReloadSeconds) : 0f;
    public bool ActiveEnemyHasArmor => ActiveEnemy != null && ActiveEnemy.alive && ActiveEnemy.hasArmor;
    public bool IsStaggered => Time.time < staggerEnd;
    public bool IsZoomed => zoom;
    public bool IsFreeCam => freeCamActive;
    public bool IsBoardMode => boardMode;
    public string Callsign => currentCallsign;
    public bool IsTypingCallsign => hud != null && hud.IsTypingCallsign;

    public static string SanitizeCallsign(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var chars = new List<char>(3);
        for (int i = 0; i < raw.Length && chars.Count < 3; i++)
        {
            char c = char.ToUpperInvariant(raw[i]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                chars.Add(c);
        }
        return new string(chars.ToArray());
    }

    public void SetCallsign(string raw, bool updateLatestScoreEntry = false)
    {
        string clean = SanitizeCallsign(raw);
        if (string.IsNullOrEmpty(clean)) clean = NextAutoCallsign();
        currentCallsign = clean;
        PlayerPrefs.SetString("last_callsign", currentCallsign);

        if (updateLatestScoreEntry && state == GameState.Score && lastSavedEntryRank >= 0)
        {
            string key = BoardKeyFor(lastSavedDuration);
            var b = LoadBoard(key);
            if (lastSavedEntryRank < b.entries.Count && b.entries[lastSavedEntryRank].score == score)
            {
                b.entries[lastSavedEntryRank].tag = currentCallsign;
                PlayerPrefs.SetString(key, JsonUtility.ToJson(b));
                PlayerPrefs.Save();
            }
        }
        PublishBoothState(true);
    }

    string NextAutoCallsign()
    {
        int n = PlayerPrefs.GetInt("next_player_num", 1);
        return "P" + Mathf.Clamp(n, 1, 99).ToString("00");
    }

    void AdvanceAutoCallsign()
    {
        int n = PlayerPrefs.GetInt("next_player_num", 1);
        n = (n % 99) + 1;
        PlayerPrefs.SetInt("next_player_num", n);
        currentCallsign = "P" + n.ToString("00");
        PlayerPrefs.SetString("last_callsign", currentCallsign);
    }

    public void ToggleBoardMode()
    {
        boardMode = !boardMode;
        if (boardMode && freeCamActive) freeCamActive = false;
        PublishBoothState(true);
    }

    public void PublishBoothState(bool force = false)
    {
        if (!force && Time.unscaledTime < nextBoothSyncAt) return;
        nextBoothSyncAt = Time.unscaledTime + .5f;
        var payload = new BoothPayload
        {
            state = state.ToString(),
            callsign = currentCallsign,
            duration = duration,
            timeLeft = left,
            score = score,
            streak = streak,
            eliminated = eliminatedCount,
            top75 = GetTopEntries(BoothSeconds),
            top150 = GetTopEntries(CompetitiveSeconds)
        };
        BoothPublishState(JsonUtility.ToJson(payload));
    }

    public void ToggleFreeCam()
    {
        if (!freeCamActive)
        {
            stateBeforeFreeCam = state;
            freeCamActive = true;
            holding = virtualDuck = zoom = zoomToggle = false;
            freeCamPos = cam.transform.position + new Vector3(-2.5f, 2.2f, -3.5f);
            Vector3 eul = cam.transform.eulerAngles;
            freeCamYaw = eul.y;
            freeCamPitch = eul.x > 180f ? eul.x - 360f : eul.x;
        }
        else
        {
            freeCamActive = false;
            state = stateBeforeFreeCam;
        }
    }
    public bool IsHolding => holding;
    public bool IsDucking => IsDuckActive;
    public bool HasFiredOnce => hasFiredOnce;
    public bool IsEnemyExposed => PeekActive && !fake;
    public bool IsDangerTelegraph => state == GameState.Play && PeekActive && !fake && Time.time >= peekEnd - (IsCompetitive ? .38f : .58f) && !enemyShotThisPeek;
    public string StatusMessage => message;
    public float DamagePulse => damageFlash;
    public float TimerPenaltyPulse => timerPenaltyFlash;
    public float NearMissPulse => nearMissFlash;
    public float KillPulse => killFlash;
    public float HitMarkerTimer => hitMarkerTimer;
    public bool HitMarkerCrit => hitMarkerCrit;
    public Vector2 AimScreenPos => aimScreenPos;
    public float ScoreElapsed => state == GameState.Score ? Time.time - stateTime : 0f;
    public int LastScoreRank => lastRank;

    EnemyUnit ActiveEnemy => (activeEnemyIdx >= 0 && activeEnemyIdx < enemies.Count) ? enemies[activeEnemyIdx] : null;

    Vector3 GetActiveEnemyAimPoint()
    {
        var e = ActiveEnemy;
        return e != null ? e.peekPos + new Vector3(0f, 1.32f, 0f) : new Vector3(-.75f, 1.32f, 10.2f);
    }

    public bool TryGetEnemyBarScreenPos(out Vector2 screenPos)
    {
        var e = ActiveEnemy;
        if (e == null || cam == null || !PeekActive || !e.alive || (IsCompetitive && fake)) { screenPos = Vector2.zero; return false; }
        Vector3 world = e.root.position + new Vector3(0f, 2.02f, 0f);
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z <= 0f) { screenPos = Vector2.zero; return false; }
        screenPos = new Vector2(sp.x, sp.y);
        return true;
    }

    public bool TryDequeuePopup(out PopupEvent ev)
    {
        if (popupQueue.Count > 0) { ev = popupQueue.Dequeue(); return true; }
        ev = default;
        return false;
    }

    bool IsDuckActive => holding || virtualDuck || virtualPad[2]
        || (Keyboard.current != null && (Keyboard.current.sKey.isPressed || Keyboard.current.spaceKey.isPressed))
        || (Mouse.current != null && Mouse.current.rightButton.isPressed)
        || IsStaggered;

    public List<int> GetTopScores(float seconds) => LoadBoard(BoardKeyFor(seconds)).scores;
    public List<ScoreEntry> GetTopEntries(float seconds) => LoadBoard(BoardKeyFor(seconds)).entries;
    public void StartBooth() { boardMode = false; Begin(BoothSeconds); }
    public void StartCompetitive() { boardMode = false; Begin(CompetitiveSeconds); }
    public void ReturnToAttract() { state = GameState.Attract; PublishBoothState(true); }
    public void TriggerReload() => Reload();
    public void ToggleZoom() { if (state == GameState.Play) zoomToggle = !zoomToggle; }
    public void SetVirtualDuck(bool pressed) => virtualDuck = pressed;
    public void SetVirtualPad(int index, bool pressed)
    {
        if (index >= 0 && index < virtualPad.Length) virtualPad[index] = pressed;
    }

    void Start()
    {
        cam = Camera.main;
        cam.nearClipPlane = .1f;
        cam.transform.position = new Vector3(-.52f, 1.48f, -2.95f);
        cam.transform.LookAt(new Vector3(-.2f, 1.24f, 9.6f));
        aimScreenPos = new Vector2(Screen.width * .5f, Screen.height * .5f);

        RenderSettings.fog = true;
        BuildBeachDiorama();
        BuildScene();
        Coast();
        AddAtmosphere();

        sfx = gameObject.AddComponent<FrontAudio>();
        currentCallsign = SanitizeCallsign(PlayerPrefs.GetString("last_callsign", ""));
        if (string.IsNullOrEmpty(currentCallsign)) currentCallsign = NextAutoCallsign();
        boardMode = BoothIsBoardMode() != 0;
        ResetRound(BoothSeconds);
        state = GameState.Attract;

        hud = gameObject.AddComponent<FrontHud>();
        hud.Bind(this);
        PublishBoothState(true);
    }

    static Transform FindDeep(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    Mesh cleanedBritishMesh;

    // Removes the hidden white Std_Skin_Leg submesh poking through the trousers AND strips
    // the 129 cross-leg weighted bridging triangles in textile.001 that stretch between the knees!
    void CleanBritishSoldierMesh(GameObject soldier)
    {
        if (soldier == null) return;
        var smr = soldier.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null || smr.sharedMesh == null) return;

        if (cleanedBritishMesh == null)
        {
            var src = smr.sharedMesh;
            if (!src.isReadable)
            {
                var matsFallback = smr.sharedMaterials;
                for (int s = 0; s < matsFallback.Length; s++)
                {
                    if (matsFallback[s] != null && matsFallback[s].name.Contains("Std_Skin_Leg"))
                    {
                        var invis = new Material(matsFallback[s]);
                        invis.SetFloat("_Surface", 1f);
                        invis.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
                        invis.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        invis.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        invis.SetFloat("_ZWrite", 0f);
                        invis.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        matsFallback[s] = invis;
                    }
                }
                smr.sharedMaterials = matsFallback;
                return;
            }
            var m = Instantiate(src);
            m.name = src.name + "_Cleaned";
            var mats = smr.sharedMaterials;
            var verts = m.vertices;
            var bws = m.boneWeights;
            var bones = smr.bones;

            var isLeftBone = new bool[bones.Length];
            var isRightBone = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                string bn = bones[b] != null ? bones[b].name : "";
                if (bn.Contains("Left")) isLeftBone[b] = true;
                else if (bn.Contains("Right")) isRightBone[b] = true;
            }

            for (int s = 0; s < m.subMeshCount; s++)
            {
                string mn = (mats != null && s < mats.Length && mats[s] != null) ? mats[s].name : "";
                if (mn.Contains("Std_Skin_Leg"))
                {
                    m.SetTriangles(System.Array.Empty<int>(), s);
                    continue;
                }
                if (mn.Contains("textile") && bws != null && bws.Length == verts.Length)
                {
                    var tris = m.GetTriangles(s);
                    var kept = new List<int>(tris.Length);
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                        float yAvg = (verts[a].y + verts[b].y + verts[c].y) * .3333f;
                        if (yAvg >= .18f && yAvg <= .78f)
                        {
                            int biA = bws[a].boneIndex0, biB = bws[b].boneIndex0, biC = bws[c].boneIndex0;
                            bool anyL = (biA < isLeftBone.Length && isLeftBone[biA])
                                || (biB < isLeftBone.Length && isLeftBone[biB])
                                || (biC < isLeftBone.Length && isLeftBone[biC]);
                            bool anyR = (biA < isRightBone.Length && isRightBone[biA])
                                || (biB < isRightBone.Length && isRightBone[biB])
                                || (biC < isRightBone.Length && isRightBone[biC]);
                            if (anyL && anyR) continue;
                        }
                        kept.Add(a); kept.Add(b); kept.Add(c);
                    }
                    m.SetTriangles(kept, s);
                }
            }
            cleanedBritishMesh = m;
        }
        smr.sharedMesh = cleanedBritishMesh;

        // Warm walnut wood & gunmetal finish on BritishSoldier's Lee-Enfield rifle (prevents chalk-white glare)
        var rMats = smr.sharedMaterials;
        bool changedMat = false;
        for (int s = 0; s < rMats.Length; s++)
        {
            if (rMats[s] == null) continue;
            string mn = rMats[s].name;
            if (mn.Contains("default1_20") || mn.Contains("default1_22"))
            {
                var wm = new Material(rMats[s]);
                wm.SetColor("_BaseColor", new Color(.48f, .31f, .20f, 1f));
                wm.SetFloat("_Smoothness", .34f);
                rMats[s] = wm;
                changedMat = true;
            }
            else if (mn.Contains("default1_21"))
            {
                var sm = new Material(rMats[s]);
                sm.SetColor("_BaseColor", new Color(.26f, .28f, .31f, 1f));
                sm.SetFloat("_Metallic", .75f);
                sm.SetFloat("_Smoothness", .52f);
                rMats[s] = sm;
                changedMat = true;
            }
        }
        if (changedMat) smr.sharedMaterials = rMats;
    }

    void BuildScene()
    {
        var playerPrefab = Resources.Load<GameObject>("Soldiers/BritishSoldier");
        if (playerPrefab != null)
        {
            me = Instantiate(playerPrefab, transform).transform;
            CleanBritishSoldierMesh(me.gameObject);
            me.name = "Player_BritishSoldier";
            me.position = new Vector3(-1.05f, 0f, -.90f);
            playerAnimator = me.GetComponent<Animator>();
            playerMuzzle = FindDeep(me, "Muzzle");
            playerRig = BuildSoldierRig(me, true);
            shoulders = null;
            usingRealPlayer = true;
            PlaySoldierState(playerAnimator, ref playerAnimState, "Crouch", 0f);
        }
        else
        {
            me = LoadModel("Infantry", transform);
            shoulders = new GameObject("Shoulders").transform;
            shoulders.SetParent(me, false);
            shoulders.localPosition = new Vector3(0, 1.32f, .08f);
            LoadModel("Arms", shoulders).localPosition = -shoulders.localPosition;
            AddDistanceMesh(me, "Infantry", .24f);
            AddDistanceMesh(shoulders.GetChild(0), "Arms", .19f);
            me.position = new Vector3(-1.05f, -.28f, -.85f);
            usingRealPlayer = false;
        }

        // 3 distinct enemies behind their own zero-clip cover (bunker wing, sandbag nest, brick wall)
        var enemyPrefab = Resources.Load<GameObject>("Soldiers/Panzergrenadier");
        if (enemyPrefab != null)
        {
            CreateEnemy(0, "BUNKER", new Vector3(1.55f, GetBeachHeight(1.55f, 12.40f) - .24f, 12.40f), new Vector3(1.55f, GetBeachHeight(1.55f, 12.40f), 12.40f), 145f, enemyPrefab);
            CreateEnemy(1, "SANDBAGS", new Vector3(-.75f, GetBeachHeight(-.75f, 10.18f) - .35f, 10.18f), new Vector3(-.75f, GetBeachHeight(-.75f, 10.18f), 10.18f), 170f, enemyPrefab);
            CreateEnemy(2, "BRICK WALL", new Vector3(-3.40f, GetBeachHeight(-3.40f, 8.38f), 8.38f), new Vector3(-2.30f, GetBeachHeight(-2.30f, 8.38f), 8.38f), 195f, enemyPrefab);
        }
        else
        {
            CreateEnemy(0, "BUNKER", new Vector3(1.55f, -.62f, 12.40f), new Vector3(1.55f, .02f, 12.40f), 145f, null);
            CreateEnemy(1, "SANDBAGS", new Vector3(-.75f, -.62f, 10.18f), new Vector3(-.75f, .04f, 10.18f), 170f, null);
            CreateEnemy(2, "BRICK WALL", new Vector3(-3.35f, -.52f, 8.38f), new Vector3(-2.36f, .02f, 8.38f), 195f, null);
        }

        // Extra autonomous AI skirmish squads fighting down the expanded Normandy flanks (visible in Free Cam & wide views!)
        BuildSkirmishSquads(playerPrefab, enemyPrefab);

        // Warm rim lights over the 3 enemy positions so silhouettes read clearly in the storm
        Vector3[] rims = { new Vector3(1.35f, 2.25f, 11.1f), new Vector3(-.75f, 2.15f, 8.9f), new Vector3(-2.45f, 2.15f, 7.1f) };
        for (int i = 0; i < rims.Length; i++)
        {
            var l = new GameObject("Enemy Rim " + i).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.position = rims[i];
            l.range = 4.2f;
            l.intensity = 2.8f;
            l.color = i == 0 ? new Color(1f, .72f, .42f) : new Color(.92f, .86f, .78f);
        }

        // Ambient diagonal battlefield tracers
        var tMat = GetTracerMaterial();
        for (int i = 0; i < 6; i++)
        {
            var t = Shape(PrimitiveType.Cube, new Vector3(-10 + i * 4.5f, 4.8f + i % 3, 15 + i % 4), new Vector3(2.1f, .052f, .052f), new Color(1f, .88f, .52f));
            var tracerRenderer = t.GetComponent<Renderer>();
            tracerRenderer.sharedMaterial = tMat;
            tracerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracerRenderer.receiveShadows = false;
            t.rotation = Quaternion.Euler(0, 0, -24);
            tracers.Add(t);
        }

        // Dedicated incoming enemy suppression tracer + fast player shot tracer
        incomingTracer = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(2.4f, .085f, .085f), new Color(1f, .45f, .2f));
        var incMat = new Material(tMat);
        incMat.SetColor("_BaseColor", new Color(1f, .62f, .28f, 1f));
        incMat.SetColor("_EmissionColor", new Color(5.2f, 1.8f, .45f, 1f));
        incomingTracer.GetComponent<Renderer>().sharedMaterial = incMat;
        incomingTracer.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        incomingTracer.gameObject.SetActive(false);

        playerTracer = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(1.9f, .055f, .055f), new Color(1f, .92f, .58f));
        var ptMat = new Material(tMat);
        ptMat.SetColor("_EmissionColor", new Color(5.0f, 3.6f, 1.1f, 1f));
        playerTracer.GetComponent<Renderer>().sharedMaterial = ptMat;
        playerTracer.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        playerTracer.gameObject.SetActive(false);

        // Lightweight pooled impact sparks/dust quads (WebGL-cheap)
        for (int i = 0; i < 6; i++)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(puff.GetComponent<Collider>());
            var pr = puff.GetComponent<Renderer>();
            pr.sharedMaterial = ptMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puff.transform.SetParent(transform, false);
            puff.SetActive(false);
            impactPuffs.Add(puff.transform);
            impactAges.Add(-1f);
        }

        flash = Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .16f, Color.yellow);
        var flashRenderer = flash.GetComponent<Renderer>();
        var flashMat = new Material(tMat);
        flashMat.SetColor("_EmissionColor", new Color(4.8f, 2.9f, 1.0f, 1f));
        flashRenderer.sharedMaterial = flashMat;
        flashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        gun = LoadModel("Rifle", cam.transform);
        AddDistanceMesh(gun, "Rifle", .32f);
    }

    static void PlaySoldierState(Animator anim, ref string currentState, string targetState, float fade = 0.10f, bool restart = false)
    {
        if (anim == null || !anim.isActiveAndEnabled || !anim.gameObject.activeInHierarchy) return;
        if (!restart && currentState == targetState) return;
        currentState = targetState;
        if (fade <= 0.001f) anim.Play(targetState, 0, 0f);
        else anim.CrossFadeInFixedTime(targetState, fade, 0, restart ? 0f : float.NegativeInfinity);
    }

    SoldierRig BuildSoldierRig(Transform root, bool isBritish)
    {
        var weapon = FindDeep(root, "Weapon");
        return new SoldierRig
        {
            root = root,
            isBritish = isBritish,
            weapon = weapon,
            muzzle = FindDeep(root, "Muzzle"),
            rightHand = FindDeep(root, isBritish ? "RightHand" : "mixamorig:RightHand_46"),
            leftHand = FindDeep(root, isBritish ? "LeftHand" : "mixamorig:LeftHand_22"),
            hips = FindDeep(root, isBritish ? "Hips" : "mixamorig:Hips_63"),
            spine = FindDeep(root, isBritish ? "Spine" : "mixamorig:Spine_52"),
            leftUpLeg = FindDeep(root, isBritish ? "LeftUpLeg" : "mixamorig:LeftUpLeg_57"),
            leftLeg = FindDeep(root, isBritish ? "LeftLeg" : "mixamorig:LeftLeg_56"),
            leftFoot = FindDeep(root, isBritish ? "LeftFoot" : "mixamorig:LeftFoot_55"),
            rightUpLeg = FindDeep(root, isBritish ? "RightUpLeg" : "mixamorig:RightUpLeg_62"),
            rightLeg = FindDeep(root, isBritish ? "RightLeg" : "mixamorig:RightLeg_61"),
            rightFoot = FindDeep(root, isBritish ? "RightFoot" : "mixamorig:RightFoot_60"),
            gripOffset = isBritish ? new Vector3(0f, .025f, -.04f) : new Vector3(0f, .02f, .02f)
        };
    }

    // Exact 2-hand weapon alignment so rifles NEVER hang between legs, float crooked, or poke through cover walls!
    void AlignWeaponRig(SoldierRig rig, float kick, bool portArms = false)
    {
        if (rig == null || rig.weapon == null || rig.rightHand == null || rig.leftHand == null) return;
        Vector3 rh = rig.rightHand.position;
        Vector3 lh = rig.leftHand.position;
        Vector3 aimDir = lh - rh;
        if (aimDir.sqrMagnitude < .015f) aimDir = rig.root.forward;
        else aimDir.Normalize();
        if (Vector3.Dot(aimDir, rig.root.forward) < .15f) aimDir = Vector3.Lerp(rig.root.forward, aimDir, .25f).normalized;
        if (portArms) aimDir = (aimDir * .55f + Vector3.up * .32f - rig.root.right * .46f).normalized;
        Quaternion rot = Quaternion.LookRotation(aimDir, Vector3.up);
        if (kick > .001f) rot = rot * Quaternion.Euler(-kick * 6.5f, 0f, 0f);
        rig.weapon.rotation = rot;
        rig.weapon.position = rh + rot * rig.gripOffset - aimDir * (kick * .055f);
    }

    void UndoPlayerWalkStride()
    {
        if (playerRig == null || !playerRig.hasAppliedStride) return;
        playerRig.hasAppliedStride = false;
        if (playerRig.hips != null) playerRig.hips.localPosition -= playerRig.prevHipsDelta;
        if (playerRig.leftUpLeg != null) playerRig.leftUpLeg.localRotation *= Quaternion.Inverse(playerRig.prevLUpD);
        if (playerRig.rightUpLeg != null) playerRig.rightUpLeg.localRotation *= Quaternion.Inverse(playerRig.prevRUpD);
        if (playerRig.leftLeg != null) playerRig.leftLeg.localRotation *= Quaternion.Inverse(playerRig.prevLLegD);
        if (playerRig.rightLeg != null) playerRig.rightLeg.localRotation *= Quaternion.Inverse(playerRig.prevRLegD);
        if (playerRig.leftFoot != null) playerRig.leftFoot.localRotation *= Quaternion.Inverse(playerRig.prevLFootD);
        if (playerRig.rightFoot != null) playerRig.rightFoot.localRotation *= Quaternion.Inverse(playerRig.prevRFootD);
        if (playerRig.spine != null) playerRig.spine.localRotation *= Quaternion.Inverse(playerRig.prevSpineD);
        playerRig.prevHipsDelta = Vector3.zero;
        playerRig.prevLUpD = playerRig.prevRUpD = playerRig.prevLLegD = playerRig.prevRLegD =
            playerRig.prevLFootD = playerRig.prevRFootD = playerRig.prevSpineD = Quaternion.identity;
    }

    void ApplyPlayerWalkStride()
    {
        if (playerRig == null || !usingRealPlayer || playerRig.hips == null) return;
        float speedMag = Mathf.Clamp01(Mathf.Abs(playerMoveVel) / 2.2f);
        if (speedMag < .02f && recoilKick < .01f) return;

        float dirSign = speedMag >= .02f ? Mathf.Sign(playerMoveVel) : 1f;
        float phase = playerStridePhase;
        float sA = Mathf.Sin(phase);
        float cA = Mathf.Cos(phase);
        bool crouched = IsDuckActive;
        float amp = speedMag * (crouched ? 11f : 17f);

        playerRig.prevLUpD = Quaternion.Euler(-sA * amp * .65f, 0f, Mathf.Max(0f, -sA * dirSign) * amp * .35f);
        playerRig.prevRUpD = Quaternion.Euler(sA * amp * .65f, 0f, -Mathf.Max(0f, sA * dirSign) * amp * .35f);
        playerRig.prevLLegD = Quaternion.Euler(Mathf.Max(0f, cA) * amp * .55f, 0f, 0f);
        playerRig.prevRLegD = Quaternion.Euler(Mathf.Max(0f, -cA) * amp * .55f, 0f, 0f);
        playerRig.prevLFootD = Quaternion.Euler(sA * amp * .2f, 0f, 0f);
        playerRig.prevRFootD = Quaternion.Euler(-sA * amp * .2f, 0f, 0f);
        playerRig.prevSpineD = Quaternion.Euler(-recoilKick * 5.5f, sA * speedMag * 4f, -dirSign * speedMag * 3.5f);
        playerRig.prevHipsDelta = new Vector3(0f, Mathf.Abs(sA) * speedMag * (crouched ? .025f : .042f), 0f);

        if (playerRig.leftUpLeg != null) playerRig.leftUpLeg.localRotation *= playerRig.prevLUpD;
        if (playerRig.rightUpLeg != null) playerRig.rightUpLeg.localRotation *= playerRig.prevRUpD;
        if (playerRig.leftLeg != null) playerRig.leftLeg.localRotation *= playerRig.prevLLegD;
        if (playerRig.rightLeg != null) playerRig.rightLeg.localRotation *= playerRig.prevRLegD;
        if (playerRig.leftFoot != null) playerRig.leftFoot.localRotation *= playerRig.prevLFootD;
        if (playerRig.rightFoot != null) playerRig.rightFoot.localRotation *= playerRig.prevRFootD;
        if (playerRig.spine != null) playerRig.spine.localRotation *= playerRig.prevSpineD;
        playerRig.hips.localPosition += playerRig.prevHipsDelta;
        playerRig.hasAppliedStride = true;
    }

    void LateUpdate()
    {
        // 1. Procedural leg stride for player lateral movement (zero sliding!)
        ApplyPlayerWalkStride();
        // 2. Lock player rifle cleanly into BOTH hands (port-arms high-ready when crouched so barrel never clips wall!)
        AlignWeaponRig(playerRig, recoilKick, aimAmount < .45f);
        // 3. Lock all 3 combat enemy rifles cleanly into BOTH hands
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e.alive && e.rig != null)
                AlignWeaponRig(e.rig, Time.time < e.shootLockUntil ? Mathf.Clamp01((e.shootLockUntil - Time.time) * 2.2f) : 0f, e.aimBlend < .45f);
        }
        // 4. Lock all Free-Cam AI squad rifles cleanly into BOTH hands
        for (int i = 0; i < skirmishBots.Count; i++)
        {
            var b = skirmishBots[i];
            if (b.rig != null)
                AlignWeaponRig(b.rig, Time.time < b.shootUntil ? .6f : 0f, !b.peeking);
        }
    }

    void BuildSkirmishSquads(GameObject allyPrefab, GameObject enemyPrefab)
    {
        if (allyPrefab == null || enemyPrefab == null) return;
        // 4 face-to-face opposing pairs on dry ground so every AI soldier visibly fights a live opponent!
        // Pair B Axis stands elevated inside the open West flanking bunker firing window!
        (bool allied, float x, float z, float yOff, float tx, float tz)[] specs =
        {
            (true, -14.5f, .95f, 0f, -11.2f, 11.4f),     // Pair A Ally <-> Axis
            (false, -11.2f, 11.4f, 0f, -14.5f, .95f),
            (true, -21.0f, 2.55f, 0f, -24.73f, 14.24f),  // Pair B Ally <-> West Bunker Window Axis
            (false, -24.73f, 14.24f, 0f, -21.0f, 2.55f),  // Standing on interior bunker floor behind thin sill!
            (true, 13.0f, 1.35f, 0f, 17.65f, 10.35f),    // Pair C Ally <-> MG Pit Axis
            (false, 17.65f, 10.35f, 0f, 13.0f, 1.35f),   // Behind curved sandbags facing inland toward Ally!
            (true, 22.5f, 1.05f, 0f, 23.0f, 11.4f),      // Pair D Ally <-> East Axis
            (false, 23.0f, 11.4f, 0f, 22.5f, 1.05f)
        };
        for (int i = 0; i < specs.Length; i++)
        {
            var sp = specs[i];
            var go = Instantiate(sp.allied ? allyPrefab : enemyPrefab, transform);
            if (sp.allied) CleanBritishSoldierMesh(go);
            go.name = (sp.allied ? "AI_Ally_" : "AI_Axis_") + i;
            float gy = GetBeachHeight(sp.x, sp.z) + sp.yOff;
            Vector3 myPos = new Vector3(sp.x, gy, sp.z);
            Vector3 tgtPos = new Vector3(sp.tx, GetBeachHeight(sp.tx, sp.tz) + 1.25f, sp.tz);
            Vector3 dir = tgtPos - myPos;
            dir.y = 0f;
            float faceYaw = dir.sqrMagnitude > .01f ? Quaternion.LookRotation(dir).eulerAngles.y : (sp.allied ? 0f : 180f);
            go.transform.position = myPos;
            go.transform.rotation = Quaternion.Euler(0f, faceYaw, 0f);
            var rig = BuildSoldierRig(go.transform, sp.allied);
            if (!sp.allied && rig.weapon != null)
            {
                var rifle = LoadModel("Rifle", rig.weapon);
                rifle.localPosition = new Vector3(-.02f, .03f, 0f);
                rifle.localRotation = Quaternion.identity;
            }
            var anim = go.GetComponent<Animator>();
            var bot = new SkirmishBot
            {
                allied = sp.allied,
                root = go.transform,
                animator = anim,
                rig = rig,
                basePos = myPos,
                targetPos = tgtPos,
                baseYaw = faceYaw,
                nextActionAt = Time.time + .4f + i * .35f
            };
            PlaySoldierState(anim, ref bot.animState, "Crouch", 0f);
            skirmishBots.Add(bot);
        }

        // Pool of glowing AI skirmish tracers across the wide beach
        var tMat = GetTracerMaterial();
        for (int i = 0; i < 8; i++)
        {
            var tr = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(1.9f, .05f, .05f), new Color(1f, .78f, .35f));
            var r = tr.GetComponent<Renderer>();
            r.sharedMaterial = tMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.gameObject.SetActive(false);
            skirmishTracers.Add(new AmbientTracer { tf = tr, progress = -1f });
        }
    }

    void UpdateSkirmishSquads(float dt)
    {
        for (int i = 0; i < skirmishBots.Count; i++)
        {
            var b = skirmishBots[i];
            if (Time.time >= b.nextActionAt)
            {
                b.peeking = !b.peeking;
                b.nextActionAt = Time.time + (b.peeking ? Random.Range(1.2f, 2.2f) : Random.Range(.9f, 1.8f));
                if (b.peeking && b.animator != null)
                {
                    PlaySoldierState(b.animator, ref b.animState, "Shoot", .05f, true);
                    b.shootUntil = Time.time + .42f;
                    Vector3 from = b.rig.muzzle != null ? b.rig.muzzle.position : b.root.position + Vector3.up * 1.35f;
                    Vector3 dir = (b.targetPos - from).normalized;
                    SpawnMuzzleSparks(from, dir, 6, 8.5f, .38f);
                    // Launch tracer
                    for (int k = 0; k < skirmishTracers.Count; k++)
                    {
                        var tr = skirmishTracers[k];
                        if (tr.active) continue;
                        tr.active = true;
                        tr.from = from;
                        tr.to = b.targetPos + Random.insideUnitSphere * .65f;
                        tr.progress = 0f;
                        tr.tf.gameObject.SetActive(true);
                        break;
                    }
                    if (freeCamActive && sfx != null && Vector3.Distance(cam.transform.position, from) < 28f)
                        sfx.PlayEnemyShot();
                }
            }
            if (b.animator != null && Time.time >= b.shootUntil)
                PlaySoldierState(b.animator, ref b.animState, b.peeking ? "Aim" : "Crouch", .14f);
            float yOff = b.peeking ? 0f : -.16f;
            b.root.position = Vector3.Lerp(b.root.position, b.basePos + new Vector3(0f, yOff, 0f), 1f - Mathf.Exp(-8f * dt));
        }
        for (int i = 0; i < skirmishTracers.Count; i++)
        {
            var tr = skirmishTracers[i];
            if (!tr.active) continue;
            tr.progress += dt * 4.5f;
            if (tr.progress >= 1f) { tr.active = false; tr.tf.gameObject.SetActive(false); continue; }
            tr.tf.position = Vector3.Lerp(tr.from, tr.to, tr.progress);
            tr.tf.LookAt(tr.to);
            tr.tf.Rotate(0f, 90f, 0f);
        }
    }

    void UpdateFreeCam(float dt)
    {
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
        {
            Vector2 delta = mouse.delta.ReadValue();
            freeCamYaw += delta.x * .22f;
            freeCamPitch = Mathf.Clamp(freeCamPitch - delta.y * .22f, -72f, 72f);
        }
        Quaternion rot = Quaternion.Euler(freeCamPitch, freeCamYaw, 0f);
        Vector3 moveVec = Vector3.zero;
        if (keys != null)
        {
            if (keys.wKey.isPressed) moveVec += rot * Vector3.forward;
            if (keys.sKey.isPressed) moveVec -= rot * Vector3.forward;
            if (keys.dKey.isPressed) moveVec += rot * Vector3.right;
            if (keys.aKey.isPressed) moveVec -= rot * Vector3.right;
            if (keys.eKey.isPressed) moveVec += Vector3.up;
            if (keys.qKey.isPressed) moveVec += Vector3.down;
        }
        float speed = (keys != null && keys.leftShiftKey.isPressed) ? 18f : 7.5f;
        if (moveVec.sqrMagnitude > .01f) freeCamPos += moveVec.normalized * (speed * dt);
        freeCamPos.x = Mathf.Clamp(freeCamPos.x, -62f, 62f);
        freeCamPos.z = Mathf.Clamp(freeCamPos.z, -16f, 72f);
        float minH = Mathf.Max(GetBeachHeight(freeCamPos.x, freeCamPos.z), -.1f) + .6f;
        freeCamPos.y = Mathf.Clamp(freeCamPos.y, minH, 32f);
        cam.transform.position = freeCamPos;
        cam.transform.rotation = rot;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 60f, 1f - Mathf.Exp(-8f * dt));
    }

    void CreateEnemy(int index, string label, Vector3 hidePos, Vector3 peekPos, float hideYaw, GameObject enemyPrefab)
    {
        Transform root;
        Transform sh = null;
        Animator anim = null;
        SoldierRig rig = null;
        Transform headBone = null;
        Transform muzzle = null;

        if (enemyPrefab != null)
        {
            root = Instantiate(enemyPrefab, transform).transform;
            root.name = "Enemy_" + index;
            anim = root.GetComponent<Animator>();
            headBone = FindDeep(root, "mixamorig:Head_0");
            muzzle = FindDeep(root, "Muzzle");
            rig = BuildSoldierRig(root, false);
            var weaponBone = rig.weapon;
            if (weaponBone != null)
            {
                var rifle = LoadModel("Rifle", weaponBone);
                rifle.name = "EnemyRifle";
                rifle.localPosition = new Vector3(-.02f, .03f, 0f);
                rifle.localRotation = Quaternion.identity;
            }
        }
        else
        {
            root = Instantiate(me, transform);
            root.name = "Enemy_" + index;
            // Tint enemy uniform gritty weathered feldgrau & kill plastic skin/cloth shine
            var tintCache = new Dictionary<Material, Material>();
            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                var src = rend.sharedMaterial;
                if (src == null) continue;
                if (!tintCache.TryGetValue(src, out var dark))
                {
                    dark = new Material(src);
                    var c = src.GetColor("_BaseColor");
                    bool isSkin = c.r > .45f && c.r > c.g * 1.25f && c.g > c.b * 1.15f;
                    dark.SetColor("_BaseColor", isSkin
                        ? new Color(c.r * .78f, c.g * .74f, c.b * .70f, 1f)
                        : new Color(c.r * .52f, c.g * .55f, c.b * .50f, 1f));
                    if (dark.GetTexture("_MetallicGlossMap") == null && dark.GetFloat("_Metallic") < .25f)
                        dark.SetFloat("_Smoothness", isSkin ? .14f : .18f);
                    tintCache[src] = dark;
                }
                rend.sharedMaterial = dark;
                rend.SetPropertyBlock(null);
            }
            sh = root.Find("Shoulders");
            if (sh != null) sh.localRotation = Quaternion.identity; // Arms relaxed down while hidden -> ZERO wall clip!
        }

        root.position = hidePos;
        root.rotation = Quaternion.Euler(0f, hideYaw, 0f);

        // Generous booth-friendly hitboxes encoded with enemy index
        var bodyObj = new GameObject("EnemyBody_" + index);
        bodyObj.transform.SetParent(root, false);
        var bodyCol = bodyObj.AddComponent<BoxCollider>();
        bodyCol.center = new Vector3(0f, .92f, 0f);
        bodyCol.size = new Vector3(.95f, 1.15f, .95f);

        var headObj = new GameObject("EnemyHead_" + index);
        headObj.transform.SetParent(root, false);
        headObj.transform.localPosition = new Vector3(0f, 1.56f, 0f);
        var headCol = headObj.AddComponent<SphereCollider>();
        headCol.radius = .34f;

        // Red optic/muzzle danger glint
        var glint = Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .26f, Color.red, muzzle != null ? muzzle : root);
        glint.localPosition = muzzle != null ? Vector3.zero : new Vector3(.18f, 1.44f, .46f);
        var glintMat = new Material(GetTracerMaterial());
        glintMat.SetColor("_BaseColor", new Color(1f, .18f, .12f, 1f));
        glintMat.SetColor("_EmissionColor", new Color(6.5f, .45f, .2f, 1f));
        var gr = glint.GetComponent<Renderer>();
        gr.sharedMaterial = glintMat;
        gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        glint.gameObject.SetActive(false);

        var unit = new EnemyUnit
        {
            label = label,
            root = root,
            shoulders = sh,
            glint = glint,
            animator = anim,
            rig = rig,
            headBone = headBone,
            headCollider = headObj.transform,
            muzzle = muzzle,
            hidePos = hidePos,
            peekPos = peekPos,
            hideYaw = hideYaw,
            hp = 100,
            alive = true
        };
        PlaySoldierState(unit.animator, ref unit.animState, "Crouch", 0f);
        enemies.Add(unit);
    }

    void SpawnImpact(Vector3 worldPos)
    {
        for (int i = 0; i < impactPuffs.Count; i++)
        {
            if (impactAges[i] < 0f)
            {
                impactPuffs[i].position = worldPos;
                impactPuffs[i].localScale = Vector3.one * .18f;
                impactPuffs[i].gameObject.SetActive(true);
                impactAges[i] = 0f;
                return;
            }
        }
    }

    void ResetRound(float seconds)
    {
        duration = left = seconds;
        score = baseScore = streakBonusTotal = bestStreak = speedBonus = eliminatedCount = streak = 0;
        clearedAll = false;
        clearTime = 0f;
        health = enemyHealth = 100;
        ammo = MagazineSize;
        reloadEnd = staggerEnd = flashEnd = 0f;
        damageFlash = timerPenaltyFlash = nearMissFlash = hitMarkerTimer = recoilKick = shakeAmt = 0f;
        incomingProgress = playerTracerProgress = -1f;
        lastRank = -1;
        holding = zoomToggle = zoom = virtualDuck = false;
        hasFiredOnce = false;
        for (int i = 0; i < virtualPad.Length; i++) virtualPad[i] = false;
        move = lift = 0f;
        turnCursor = 0;
        activeEnemyIdx = 0;
        foreach (var e in enemies)
        {
            e.hp = ActiveEnemyMaxHp;
            e.spawnsLeft = SpawnsForMode;
            e.hasArmor = false;
            e.alive = true;
            e.respawnAt = 0f;
            e.aimBlend = 0f;
            e.shootLockUntil = 0f;
            e.root.gameObject.SetActive(true);
            e.root.position = e.hidePos;
            e.root.rotation = Quaternion.Euler(0f, e.hideYaw, 0f);
            if (e.shoulders != null) e.shoulders.localRotation = Quaternion.identity;
            if (e.glint != null) e.glint.gameObject.SetActive(false);
            PlaySoldierState(e.animator, ref e.animState, "Crouch", 0f);
        }
        playerShootLockUntil = 0f;
        PlaySoldierState(playerAnimator, ref playerAnimState, "Crouch", 0f);
        peekStart = Time.time + 1.1f;
        peekEnd = peekStart + 1.75f;
        fake = glintPlayedThisPeek = enemyShotThisPeek = false;
        popupQueue.Clear();
        if (incomingTracer != null) incomingTracer.gameObject.SetActive(false);
        if (playerTracer != null) playerTracer.gameObject.SetActive(false);
        aimAmount = 0f;
        aimScreenPos = new Vector2(Screen.width * .5f, Screen.height * .5f);
        message = IsCompetitive
            ? "COMPETITIVE: 15 enemies • No aim assist • -6s hit penalty!"
            : "Clear all 9 enemies fast for a speed bonus!";
    }

    void NextPeek()
    {
        float p = state == GameState.Play ? 1f - left / duration : 0f;

        // Revive only enemies that still have spawns remaining (max 3 spawns each)
        foreach (var e in enemies)
        {
            if (!e.alive && e.spawnsLeft > 0 && Time.time >= e.respawnAt)
            {
                e.alive = true;
                e.hp = ActiveEnemyMaxHp;
                e.hasArmor = (e.spawnsLeft == 1); // Final spawn of every lane wears armored helmet!
                e.root.gameObject.SetActive(true);
                e.root.position = e.hidePos;
            }
        }

        // Sequential one-after-another turn order across still-active lanes only
        bool found = false;
        for (int step = 0; step < enemies.Count; step++)
        {
            int candidate = (turnCursor + step) % enemies.Count;
            if (enemies[candidate].alive && enemies[candidate].spawnsLeft > 0)
            {
                activeEnemyIdx = candidate;
                turnCursor = (candidate + 1) % enemies.Count;
                found = true;
                break;
            }
        }
        // If all remaining enemies are on short respawn delay, wait for the soonest one
        if (!found)
        {
            float soonest = float.MaxValue;
            int nextIdx = -1;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].spawnsLeft > 0 && enemies[i].respawnAt < soonest)
                {
                    soonest = enemies[i].respawnAt;
                    nextIdx = i;
                }
            }
            if (nextIdx >= 0)
            {
                activeEnemyIdx = nextIdx;
                peekStart = soonest + .45f;
                peekEnd = peekStart + Mathf.Lerp(1.85f, 1.25f, p);
                fake = false;
                glintPlayedThisPeek = enemyShotThisPeek = false;
            }
            return;
        }

        bool comp = IsCompetitive;
        fake = Random.value < (comp ? .38f : .25f);
        // Competitive mode: faster peek rhythm, tighter firing windows, higher bait pressure
        peekStart = Time.time + Random.Range(comp ? .55f : .92f, comp ? .90f : 1.35f) * (1f - p * .25f);
        peekEnd = peekStart + (fake ? (comp ? .42f : .50f) : Mathf.Lerp(comp ? 1.30f : 1.85f, comp ? .85f : 1.25f, p));
        glintPlayedThisPeek = false;
        enemyShotThisPeek = false;
    }

    bool PeekActive => Time.time >= peekStart && Time.time < peekEnd;

    bool IsPointerOverUi()
    {
        if (EventSystem.current == null) return false;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            return EventSystem.current.IsPointerOverGameObject(Touchscreen.current.primaryTouch.touchId.ReadValue());
        return EventSystem.current.IsPointerOverGameObject();
    }

    void SpawnPopup(string text, Color color, Vector3 worldPos)
    {
        Vector3 sp = cam.WorldToScreenPoint(worldPos);
        if (sp.z <= 0f) sp = new Vector3(Screen.width * .5f, Screen.height * .58f, 1f);
        popupQueue.Enqueue(new PopupEvent { text = text, color = color, screenPos = new Vector2(sp.x, sp.y) });
    }

    void TriggerEnemySuppression()
    {
        var e = ActiveEnemy;
        if (state != GameState.Play || enemyShotThisPeek || fake || e == null || !e.alive) return;
        enemyShotThisPeek = true;
        if (sfx != null) sfx.PlayEnemyShot();
        if (e.animator != null)
        {
            PlaySoldierState(e.animator, ref e.animState, "Shoot", 0.02f, true);
            e.shootLockUntil = Time.time + 0.45f;
        }

        incomingFrom = e.muzzle != null ? e.muzzle.position : e.root.position + new Vector3(0f, 1.42f, 0f);
        bool ducked = IsDuckActive;
        incomingTo = ducked ? new Vector3(-1.05f + move, 1.05f, -.22f) : cam.transform.position + cam.transform.forward * .9f;
        incomingProgress = 0f;
        if (incomingTracer != null) incomingTracer.gameObject.SetActive(true);
        SpawnMuzzleSparks(incomingFrom, (incomingTo - incomingFrom).normalized, 9, 10f, .42f);

        if (ducked)
        {
            nearMissFlash = .85f;
            shakeAmt = Mathf.Max(shakeAmt, .45f);
            SpawnImpact(incomingTo);
            SpawnMuzzleSparks(incomingTo, (incomingFrom - incomingTo).normalized + Vector3.up * .4f, 10, 7.5f, .65f);
            if (sfx != null) sfx.PlayRicochet();
            SpawnPopup("RICOCHET!", new Color(.95f, .82f, .45f), incomingTo + Vector3.up * .25f);
            message = "Safe! Brick wall blocked fire";
        }
        else
        {
            ApplyPlayerHit("SUPPRESSED! DUCK (HOLD SPACE)");
        }
    }

    void ApplyPlayerHit(string reason)
    {
        bool comp = IsCompetitive;
        streak = 0;
        health -= comp ? 25 : 20;
        float penalty = ActiveHitPenalty;
        bool fullStagger = health <= 0;
        if (fullStagger)
        {
            health = 100;
            penalty += comp ? 3f : 2f; // Competitive: -9s total; Booth: -6s total
            staggerEnd = Time.time + (comp ? 1.15f : 1.0f);
        }
        else
        {
            staggerEnd = Time.time + (comp ? .75f : .65f);
        }

        // Reduce remaining clock on every hit (directly pressures the Speed Bonus!)
        left = Mathf.Max(0f, left - penalty);
        timerPenaltyFlash = 1f;
        damageFlash = 1f;
        shakeAmt = 1.0f;
        if (sfx != null) sfx.PlayDamage();

        string pLabel = $"-{Mathf.RoundToInt(penalty)}s";
        message = fullStagger ? $"STAGGERED {pLabel} — RECOVER & KEEP GOING" : $"{reason} ({pLabel})";
        SpawnPopup($"{pLabel}  STREAK RESET", new Color(1f, .34f, .26f), cam.transform.position + cam.transform.forward * 4f + Vector3.up * .4f);

        if (left <= 0f)
        {
            holding = false;
            Finish(false);
        }
    }

    void Update()
    {
        UndoPlayerWalkStride();
        float dt = Time.deltaTime;
        damageFlash = Mathf.MoveTowards(damageFlash, 0f, dt * 2.4f);
        timerPenaltyFlash = Mathf.MoveTowards(timerPenaltyFlash, 0f, dt * 1.9f);
        nearMissFlash = Mathf.MoveTowards(nearMissFlash, 0f, dt * 3.4f);
        killFlash = Mathf.MoveTowards(killFlash, 0f, dt * 3.0f);
        hitMarkerTimer = Mathf.MoveTowards(hitMarkerTimer, 0f, dt * 4.5f);
        recoilKick = Mathf.MoveTowards(recoilKick, 0f, dt * 6.5f);
        shakeAmt = Mathf.MoveTowards(shakeAmt, 0f, dt * 3.2f);
        // Brief tactile hit-stop on headshot/elimination (uses unscaled time so it snaps cleanly back!)
        if (hitStopTimer > 0f)
        {
            hitStopTimer -= Time.unscaledDeltaTime;
            if (hitStopTimer <= 0f) Time.timeScale = 1f;
        }

        Wind();
        UpdateBeachDiorama();
        UpdateSkirmishSquads(dt);

        var keys = Keyboard.current;
        bool typing = IsTypingCallsign;
        if (!typing && keys != null && (keys.bKey.wasPressedThisFrame || (boardMode && keys.escapeKey.wasPressedThisFrame)))
            ToggleBoardMode();
        if (!typing && keys != null && (keys.vKey.wasPressedThisFrame || (freeCamActive && keys.escapeKey.wasPressedThisFrame)))
            ToggleFreeCam();

        PublishBoothState(false);

        if (boardMode)
        {
            zoom = false;
            Pose(false, true, 0);
            return;
        }

        if (freeCamActive)
        {
            UpdateFreeCam(dt);
            Pose(true, false, 0);
            return;
        }

        // Update incoming & outgoing bullet tracers
        if (incomingProgress >= 0f && incomingTracer != null)
        {
            incomingProgress += dt * 5.8f;
            incomingTracer.position = Vector3.Lerp(incomingFrom, incomingTo, incomingProgress);
            incomingTracer.LookAt(incomingTo);
            incomingTracer.Rotate(0f, 90f, 0f);
            if (incomingProgress >= 1f) { incomingProgress = -1f; incomingTracer.gameObject.SetActive(false); }
        }
        if (playerTracerProgress >= 0f && playerTracer != null)
        {
            playerTracerProgress += dt * 11f;
            playerTracer.position = Vector3.Lerp(playerTracerFrom, playerTracerTo, playerTracerProgress);
            playerTracer.LookAt(playerTracerTo);
            playerTracer.Rotate(0f, 90f, 0f);
            if (playerTracerProgress >= 1f) { playerTracerProgress = -1f; playerTracer.gameObject.SetActive(false); }
        }

        // Update pooled impact sparks
        for (int i = 0; i < impactPuffs.Count; i++)
        {
            if (impactAges[i] < 0f) continue;
            impactAges[i] += dt * 4.5f;
            if (impactAges[i] >= 1f) { impactAges[i] = -1f; impactPuffs[i].gameObject.SetActive(false); continue; }
            impactPuffs[i].localScale = Vector3.one * Mathf.Lerp(.26f, .02f, impactAges[i]);
        }

        // Track aim screen coordinate smoothly
        var pointer = Pointer.current;
        if (pointer != null)
        {
            Vector2 pPos = pointer.position.ReadValue();
            if (pPos.x > 0 && pPos.y > 0 && pPos.x < Screen.width && pPos.y < Screen.height)
                aimScreenPos = pPos;
        }

        // Sequential 3-enemy peek cycle
        if (Time.time >= peekEnd)
        {
            if (state == GameState.Play && !fake && !enemyShotThisPeek && Time.time >= peekStart)
                TriggerEnemySuppression();
            NextPeek();
        }

        // Pose all 3 enemies cleanly (arms drop to 0° when tucked behind cover -> ZERO clipping!)
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (!e.alive) continue;
            bool isTurn = (i == activeEnemyIdx) && PeekActive;
            float targetAim = isTurn ? (fake ? .35f : 1f) : 0f;
            e.aimBlend = Mathf.Lerp(e.aimBlend, targetAim, 1f - Mathf.Exp(-dt * 12f));

            Vector3 targetPos = isTurn ? Vector3.Lerp(e.hidePos, e.peekPos, fake ? .48f : 1f) : e.hidePos;
            e.root.position = Vector3.Lerp(e.root.position, targetPos, 1f - Mathf.Exp(-dt * 12f));

            Vector3 toPlayer = me.position - e.root.position;
            float aimYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            float targetYaw = isTurn ? aimYaw : e.hideYaw;
            e.root.rotation = Quaternion.Slerp(e.root.rotation, Quaternion.Euler(0f, targetYaw, 0f), 1f - Mathf.Exp(-dt * 12f));

            // Arms stay lowered cleanly (0°) when hidden so hands NEVER clip through walls!
            if (e.shoulders != null)
                e.shoulders.localRotation = Quaternion.Euler(-48f * e.aimBlend, 0f, 0f);

            if (e.animator != null && Time.time >= e.shootLockUntil)
                PlaySoldierState(e.animator, ref e.animState, isTurn ? "Aim" : "Crouch", 0.14f);

            if (e.headBone != null && e.headCollider != null)
                e.headCollider.position = e.headBone.position + Vector3.up * .07f;

            bool showGlint = isTurn && !fake && IsDangerTelegraph;
            if (e.glint != null)
            {
                e.glint.gameObject.SetActive(showGlint);
                if (showGlint)
                {
                    e.glint.localScale = Vector3.one * (.20f + Mathf.PingPong(Time.time * 18f, .18f));
                    if (!glintPlayedThisPeek)
                    {
                        glintPlayedThisPeek = true;
                        if (sfx != null) sfx.PlayGlint();
                    }
                }
            }
        }

        // Ambient diagonal sky tracers
        foreach (var t in tracers)
        {
            t.position += t.right * (dt * 20f);
            if (t.position.x > 16 || t.position.y < 2.2f)
                t.position = new Vector3(Random.Range(-10f, 3f), Random.Range(5.2f, 9.6f), Random.Range(14f, 20f));
        }

        if (state == GameState.Attract)
        {
            zoom = false;
            playerMoveVel = Mathf.Lerp(playerMoveVel, 0f, 1f - Mathf.Exp(-10f * dt));
            Pose(false, true, 0);
            if (!typing && keys != null && keys.enterKey.wasPressedThisFrame) Begin(BoothSeconds);
            return;
        }
        if (state == GameState.Score)
        {
            zoom = false;
            playerMoveVel = Mathf.Lerp(playerMoveVel, 0f, 1f - Mathf.Exp(-10f * dt));
            Pose(false, true, 0);
            if (typing) stateTime += dt;
            else if (Time.time - stateTime > 10f) ReturnToAttract();
            return;
        }

        left = Mathf.Max(0, left - Time.unscaledDeltaTime);
        if (left <= 0)
        {
            holding = false;
            Finish(false);
            return;
        }

        bool a = virtualPad[0] || (keys != null && keys.aKey.isPressed);
        bool d = virtualPad[3] || (keys != null && keys.dKey.isPressed);
        bool press = pointer != null && pointer.press.wasPressedThisFrame;
        bool overUi = IsPointerOverUi();

        if (keys != null && keys.zKey.wasPressedThisFrame) zoomToggle = !zoomToggle;
        if (keys != null && keys.rKey.wasPressedThisFrame) Reload();

        bool spaceDown = keys != null && keys.spaceKey.wasPressedThisFrame;
        bool spaceUp = keys != null && keys.spaceKey.wasReleasedThisFrame;
        if (spaceDown && reloadEnd == 0 && ammo > 0 && !IsStaggered) holding = true;
        if (holding && spaceUp)
        {
            holding = false;
            Fire(false);
        }

        if (press && !overUi && reloadEnd == 0 && ammo > 0 && !IsStaggered)
        {
            virtualDuck = false;
            Fire(true);
        }

        if (reloadEnd > 0 && Time.time >= reloadEnd)
        {
            ammo = MagazineSize;
            reloadEnd = 0;
            if (sfx != null) sfx.PlayReloadDone();
            message = "Loaded — 6 / 6";
        }

        bool duckNow = IsDuckActive;
        zoom = !duckNow && zoomToggle;
        lastMoveDir = (d ? 1 : 0) - (a ? 1 : 0);
        float prevMove = move;
        // Expanded movement range (-1.65 .. +1.55 = 3.2m lateral freedom behind the wide brick wall!)
        move = Mathf.Clamp(move + lastMoveDir * dt * 3.1f, -1.65f, 1.55f);
        float instVel = (move - prevMove) / Mathf.Max(.001f, dt);
        playerMoveVel = Mathf.Lerp(playerMoveVel, instVel, 1f - Mathf.Exp(-14f * dt));
        if (Mathf.Abs(playerMoveVel) > .1f)
            playerStridePhase += dt * (duckNow ? 7.8f : 10.2f) * Mathf.Clamp01(Mathf.Abs(playerMoveVel) / 1.8f);
        Pose(!duckNow, duckNow, lastMoveDir);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            Time.timeScale = 1f;
            hitStopTimer = 0f;
            holding = virtualDuck = false;
            for (int i = 0; i < virtualPad.Length; i++) virtualPad[i] = false;
        }
    }

    void Begin(float seconds)
    {
        if (string.IsNullOrEmpty(SanitizeCallsign(currentCallsign))) currentCallsign = NextAutoCallsign();
        ResetRound(seconds);
        state = GameState.Play;
        PublishBoothState(true);
    }

    void Reload()
    {
        if (state != GameState.Play || reloadEnd > 0 || ammo >= MagazineSize) return;
        holding = false;
        reloadEnd = Time.time + ReloadSeconds;
        if (sfx != null) sfx.PlayReloadStart();
        message = "Reloading...";
    }

    void Fire(bool usePointerRay)
    {
        var e = ActiveEnemy;
        if (state != GameState.Play || ammo <= 0 || reloadEnd > 0 || Time.time < flashEnd || IsStaggered) return;
        hasFiredOnce = true;
        ammo = Mathf.Max(0, ammo - 1);
        flashEnd = Time.time + .20f;
        recoilKick = 1.0f;
        shakeAmt = Mathf.Max(shakeAmt, .28f);
        if (playerAnimator != null)
        {
            PlaySoldierState(playerAnimator, ref playerAnimState, "Shoot", 0.02f, true);
            playerShootLockUntil = Time.time + 0.45f;
        }
        if (sfx != null) sfx.PlayShot();

        bool hitBody = false;
        bool headshot = false;
        Vector3 hitWorld = e != null ? e.root.position + Vector3.up * 1.3f : cam.transform.position + cam.transform.forward * 10f;
        EnemyUnit hitUnit = null;

        if (PeekActive && !fake && e != null && e.alive)
        {
            if (usePointerRay)
            {
                Ray ray = cam.ScreenPointToRay(aimScreenPos);
                if (Physics.Raycast(ray, out RaycastHit hit, 60f))
                {
                    string n = hit.collider.gameObject.name;
                    if (n.StartsWith("EnemyHead_"))
                    {
                        int idx = int.Parse(n.Substring("EnemyHead_".Length));
                        if (idx == activeEnemyIdx) { hitBody = headshot = true; hitWorld = hit.point; hitUnit = e; }
                    }
                    else if (n.StartsWith("EnemyBody_"))
                    {
                        int idx = int.Parse(n.Substring("EnemyBody_".Length));
                        if (idx == activeEnemyIdx) { hitBody = true; hitWorld = hit.point; hitUnit = e; }
                    }
                }
                else if (!IsCompetitive)
                {
                    // Generous magnetic assist in Booth Mode only (disabled in Competitive Mode!)
                    Vector3 enemyScreen = cam.WorldToScreenPoint(e.root.position + Vector3.up * 1.25f);
                    float dist = Vector2.Distance(aimScreenPos, new Vector2(enemyScreen.x, enemyScreen.y));
                    if (enemyScreen.z > 0f && dist < Screen.height * .16f)
                    {
                        hitBody = true;
                        hitUnit = e;
                        Vector3 headScreen = cam.WorldToScreenPoint(e.root.position + Vector3.up * 1.56f);
                        headshot = Vector2.Distance(aimScreenPos, new Vector2(headScreen.x, headScreen.y)) < Screen.height * .065f;
                    }
                }
            }
            else
            {
                hitBody = true;
                hitUnit = e;
                headshot = Random.value < .28f;
            }
        }

        // Launch muzzle tracer, blazing spark burst & brass casing from visible peeking barrel position!
        Vector3 muzzlePos = zoom
            ? gun.TransformPoint(0f, .03f, .68f)
            : (playerMuzzle != null && aimAmount > .35f ? playerMuzzle.position : new Vector3(-1.05f + move + .08f, 1.38f, -.12f));
        flash.position = muzzlePos;
        flash.gameObject.SetActive(true);
        playerTracerFrom = muzzlePos;
        playerTracerTo = hitWorld;
        playerTracerProgress = 0f;
        if (playerTracer != null) playerTracer.gameObject.SetActive(true);
        SpawnImpact(hitWorld);
        Vector3 shotDir = (hitWorld - muzzlePos).normalized;
        SpawnMuzzleSparks(muzzlePos, shotDir, 14, 12f, .46f);
        SpawnBrassCasing(muzzlePos - shotDir * .45f, cam.transform.right, Vector3.up);

        if (hitBody && hitUnit != null)
        {
            bool comp = IsCompetitive;
            // Armored helmet absorbs first headshot cleanly with a big clang + spark shower!
            if (hitUnit.hasArmor && headshot)
            {
                hitUnit.hasArmor = false;
                int armorPts = comp ? 50 : 75;
                score += armorPts;
                hitMarkerTimer = 1f;
                hitMarkerCrit = true;
                killFlash = .7f;
                hitStopTimer = .04f;
                Time.timeScale = .26f;
                shakeAmt = Mathf.Max(shakeAmt, .38f);
                SpawnMuzzleSparks(hitWorld, -shotDir + Vector3.up * .5f, 16, 9f, .65f);
                if (sfx != null) sfx.PlayHit(true);
                SpawnPopup($"ARMOR CRACKED! +{armorPts}", new Color(.48f, .90f, 1f), hitWorld + Vector3.up * .35f);
                message = $"{hitUnit.label} helmet shattered — finish him!";
                if (ammo <= 0) message += " • RELOAD (R)";
                return;
            }
            streak++;
            if (streak > bestStreak) bestStreak = streak;
            int surgeMult = left < 15f ? 2 : 1;
            int multCap = comp ? 3 : 5;
            int basePts = headshot ? (comp ? 135 : 180) : (comp ? 60 : 100);
            int gain = basePts * Mathf.Min(streak, multCap) * surgeMult;

            // Dedicated Streak Maintenance Bonus (tighter in Competitive Mode!)
            int streakBonus = 0;
            if (streak == 2) streakBonus = comp ? 25 : 50;
            else if (streak == 3) streakBonus = comp ? 50 : 100;
            else if (streak == 4) streakBonus = comp ? 90 : 150;
            else if (streak >= 5) streakBonus = comp ? 150 : 250;
            streakBonus *= surgeMult;

            score += gain + streakBonus;
            streakBonusTotal += streakBonus;
            hitUnit.hp = Mathf.Max(0, hitUnit.hp - (headshot ? 50 : 25));
            enemyHealth = hitUnit.hp;
            hitMarkerTimer = 1f;
            hitMarkerCrit = headshot;
            if (headshot) { killFlash = .85f; hitStopTimer = .04f; Time.timeScale = .22f; shakeAmt = Mathf.Max(shakeAmt, .38f); }
            if (sfx != null) sfx.PlayHit(headshot);
            SpawnPopup(headshot ? $"HEADSHOT! +{gain}" : $"+{gain}", headshot ? new Color(1f, .36f, .24f) : new Color(.98f, .88f, .52f), hitWorld + Vector3.up * .25f);
            if (streakBonus > 0)
            {
                string sbLabel = streak >= 5 ? $"UNSTOPPABLE x{streak}! +{streakBonus}" : $"STREAK x{streak} BONUS +{streakBonus}";
                SpawnPopup(sbLabel, new Color(1f, .78f, .22f), hitWorld + Vector3.up * .62f);
            }
            message = streakBonus > 0
                ? $"{hitUnit.label} {(headshot ? "HEADSHOT" : "HIT")}! STREAK {streak} (+{streakBonus})"
                : (headshot ? $"{hitUnit.label} HEADSHOT! STREAK {streak}" : $"{hitUnit.label} HIT! STREAK {streak}");

            if (hitUnit.hp <= 0)
            {
                hitUnit.alive = false;
                hitUnit.spawnsLeft = Mathf.Max(0, hitUnit.spawnsLeft - 1);
                eliminatedCount++;
                hitUnit.respawnAt = hitUnit.spawnsLeft > 0 ? Time.time + 2.6f : float.MaxValue;
                hitUnit.root.gameObject.SetActive(false);
                if (hitUnit.glint != null) hitUnit.glint.gameObject.SetActive(false);
                int killPts = IsCompetitive ? 150 : 250;
                score += killPts;
                killFlash = 1.0f;
                hitStopTimer = .055f;
                Time.timeScale = .18f;
                shakeAmt = Mathf.Max(shakeAmt, .52f);
                if (sfx != null) sfx.PlayEnemyDown();
                string tag = hitUnit.spawnsLeft > 0 ? $"{hitUnit.label} DOWN! ({hitUnit.spawnsLeft} LEFT)" : $"{hitUnit.label} CLEARED!";
                SpawnPopup($"ENEMY DOWN! +{killPts}", new Color(1f, .78f, .28f), hitUnit.root.position + Vector3.up * 1.9f);
                message = $"{tag} • {eliminatedCount}/{TotalEnemies}";

                // Check if all enemies for the active mode (9 Booth / 15 Competitive) are permanently eliminated!
                if (eliminatedCount >= TotalEnemies)
                {
                    holding = false;
                    Finish(true);
                    return;
                }
                peekEnd = Time.time;
            }
        }
        else if (PeekActive && fake)
        {
            ApplyPlayerHit("BAITED BY FAKE! STREAK RESET");
        }
        else
        {
            streak = 0;
            if (IsCompetitive && score > 0)
            {
                int missPen = Mathf.Min(score, 20);
                score -= missPen;
                message = $"Missed (-{missPen} pts) — track the active cover!";
                SpawnPopup($"MISS -{missPen}", new Color(.95f, .48f, .42f), cam.transform.position + cam.transform.forward * 5f);
            }
            else
            {
                message = "Missed — track the active cover!";
                SpawnPopup("MISS", new Color(.78f, .82f, .86f), cam.transform.position + cam.transform.forward * 5f);
            }
        }

        if (ammo <= 0) message += " • RELOAD (R)";
    }

    string BoardKey => BoardKeyFor(duration);
    string BoardKeyFor(float seconds) => "top" + Mathf.RoundToInt(seconds);

    Board LoadBoard(string key)
    {
        var board = JsonUtility.FromJson<Board>(PlayerPrefs.GetString(key, "{}"));
        if (board == null) board = new Board();
        if (board.scores == null) board.scores = new List<int>();
        if (board.entries == null) board.entries = new List<ScoreEntry>();
        // Seamless migration for previously saved anonymous numeric scores
        if (board.entries.Count == 0 && board.scores.Count > 0)
        {
            for (int i = 0; i < board.scores.Count; i++)
                board.entries.Add(new ScoreEntry { tag = "P" + (i + 1).ToString("00"), score = board.scores[i], seconds = 0f });
        }
        return board;
    }

    void Finish(bool victory)
    {
        Time.timeScale = 1f;
        hitStopTimer = 0f;
        clearedAll = victory;
        baseScore = score;
        clearTime = Mathf.Clamp(duration - left, 0f, duration);
        speedBonus = victory ? Mathf.RoundToInt(Mathf.Max(0f, left) * ActiveSpeedBonusPerSec) : 0;
        score = baseScore + speedBonus;

        string tag = SanitizeCallsign(currentCallsign);
        if (string.IsNullOrEmpty(tag)) tag = NextAutoCallsign();
        currentCallsign = tag;

        var board = LoadBoard(BoardKey);
        var entry = new ScoreEntry { tag = tag, score = score, seconds = clearTime };
        board.entries.Add(entry);
        board.entries.Sort((x, y) => y.score.CompareTo(x.score));
        lastRank = board.entries.IndexOf(entry);
        if (board.entries.Count > 5) board.entries.RemoveRange(5, board.entries.Count - 5);
        if (lastRank >= 5) lastRank = -1;
        lastSavedEntryRank = lastRank;
        lastSavedDuration = duration;

        board.scores.Clear();
        for (int i = 0; i < board.entries.Count; i++) board.scores.Add(board.entries[i].score);

        PlayerPrefs.SetString(BoardKey, JsonUtility.ToJson(board));
        PlayerPrefs.Save();
        // Prepare next auto callsign only if current player used an auto P## tag
        if (tag.Length == 3 && tag[0] == 'P' && char.IsDigit(tag[1]) && char.IsDigit(tag[2]))
            AdvanceAutoCallsign();

        state = GameState.Score;
        stateTime = Time.time;
        PublishBoothState(true);
    }

    void OnGUI()
    {
        if (hud != null) return;
    }
}
