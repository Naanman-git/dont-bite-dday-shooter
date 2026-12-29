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
    const float ReloadSeconds = 1.25f;

    [System.Serializable] class Board { public List<int> scores = new List<int>(); }

    // Keeps collider types from being stripped in WebGL builds.
    [UnityEngine.Scripting.Preserve] BoxCollider keepBox;
    [UnityEngine.Scripting.Preserve] SphereCollider keepSphere;

    GameState state = GameState.Attract;
    Transform gun, foe, flash, enemyGlint, incomingTracer;
    Camera cam;
    Transform me;
    float move, lift, recoilKick, shakeAmt, nearMissFlash;
    readonly List<Transform> tracers = new List<Transform>();
    bool zoom, zoomToggle;
    readonly bool[] virtualPad = new bool[4];
    bool virtualDuck;
    FrontAudio sfx;
    FrontHud hud;

    float left, duration, peekStart, peekEnd, reloadEnd, stateTime, flashEnd, staggerEnd, damageFlash;
    float hitMarkerTimer, incomingProgress = -1f;
    bool hitMarkerCrit, glintPlayedThisPeek, enemyShotThisPeek, enemyLaneAlt;
    Vector3 incomingFrom, incomingTo;
    int score, streak, health, enemyHealth, ammo, lastRank = -1;
    bool fake, holding, hasFiredOnce;
    string message = "";
    Vector2 aimScreenPos;

    // Pending floating popup queue consumed by FrontHud
    public struct PopupEvent { public string text; public Color color; public Vector2 screenPos; }
    readonly Queue<PopupEvent> popupQueue = new Queue<PopupEvent>();

    // Read-only HUD state surface
    public GameState CurrentState => state;
    public float TimeLeft => left;
    public float RoundDuration => duration;
    public int Score => score;
    public int Streak => streak;
    public int BaseMultiplier => Mathf.Clamp(Mathf.Max(1, streak), 1, 5);
    public bool IsFinalSurge => state == GameState.Play && left <= 15f && left > 0f;
    public int Health => health;
    public int EnemyHealth => enemyHealth;
    public int Ammo => ammo;
    public int MaxAmmo => MagazineSize;
    public bool IsReloading => reloadEnd > 0f;
    public float ReloadProgress => reloadEnd > 0f ? Mathf.Clamp01(1f - (reloadEnd - Time.time) / ReloadSeconds) : 0f;
    public bool IsStaggered => Time.time < staggerEnd;
    public bool IsZoomed => zoom;
    public bool IsHolding => holding;
    public bool IsDucking => IsDuckActive;
    public bool HasFiredOnce => hasFiredOnce;
    public bool IsEnemyExposed => PeekActive && !fake;
    public bool IsDangerTelegraph => state == GameState.Play && PeekActive && !fake && Time.time >= peekEnd - .56f && !enemyShotThisPeek;
    public string StatusMessage => message;
    public float DamagePulse => damageFlash;
    public float NearMissPulse => nearMissFlash;
    public float HitMarkerTimer => hitMarkerTimer;
    public bool HitMarkerCrit => hitMarkerCrit;
    public Vector2 AimScreenPos => aimScreenPos;
    public float ScoreElapsed => state == GameState.Score ? Time.time - stateTime : 0f;
    public int LastScoreRank => lastRank;

    public bool TryGetEnemyBarScreenPos(out Vector2 screenPos)
    {
        if (foe == null || cam == null || !PeekActive) { screenPos = Vector2.zero; return false; }
        Vector3 world = foe.position + new Vector3(0f, 1.98f, 0f);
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
    public void StartBooth() => Begin(BoothSeconds);
    public void StartCompetitive() => Begin(CompetitiveSeconds);
    public void ReturnToAttract() => state = GameState.Attract;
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
        cam.transform.position = new Vector3(-.68f, 1.40f, -2.85f);
        cam.transform.LookAt(new Vector3(.55f, 1.28f, 11.5f));
        aimScreenPos = new Vector2(Screen.width * .5f, Screen.height * .5f);

        RenderSettings.fog = true;
        BuildBeachDiorama();
        BuildScene();
        Coast();
        AddAtmosphere();

        sfx = gameObject.AddComponent<FrontAudio>();
        ResetRound(BoothSeconds);
        state = GameState.Attract;

        hud = gameObject.AddComponent<FrontHud>();
        hud.Bind(this);
    }

    void BuildScene()
    {
        if (!GameObject.Find("Static trench")) BuildCover();
        me = LoadModel("Infantry", transform);
        shoulders = new GameObject("Shoulders").transform;
        shoulders.SetParent(me, false);
        shoulders.localPosition = new Vector3(0, 1.32f, .08f);
        LoadModel("Arms", shoulders).localPosition = -shoulders.localPosition;
        AddDistanceMesh(me, "Infantry", .24f);
        AddDistanceMesh(shoulders.GetChild(0), "Arms", .19f);

        foe = Instantiate(me, transform);
        var foeShoulders = foe.Find("Shoulders");
        if (foeShoulders != null) foeShoulders.localRotation = Quaternion.Euler(-51, 0, 0);

        // Generous booth-friendly enemy hitboxes (child body + head crit zones)
        var bodyObj = new GameObject("EnemyBody");
        bodyObj.transform.SetParent(foe, false);
        var bodyCol = bodyObj.AddComponent<BoxCollider>();
        bodyCol.center = new Vector3(0f, .92f, 0f);
        bodyCol.size = new Vector3(.95f, 1.15f, .95f);

        var headObj = new GameObject("EnemyHead");
        headObj.transform.SetParent(foe, false);
        headObj.transform.localPosition = new Vector3(0f, 1.56f, 0f);
        var headCol = headObj.AddComponent<SphereCollider>();
        headCol.radius = .36f;

        // Red optic/muzzle danger glint attached to the enemy shoulder
        enemyGlint = Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .26f, Color.red, foe);
        enemyGlint.localPosition = new Vector3(.18f, 1.44f, .46f);
        var glintMat = new Material(GetTracerMaterial());
        glintMat.SetColor("_BaseColor", new Color(1f, .18f, .12f, 1f));
        glintMat.SetColor("_EmissionColor", new Color(6.5f, .45f, .2f, 1f));
        var gr = enemyGlint.GetComponent<Renderer>();
        gr.sharedMaterial = glintMat;
        gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        enemyGlint.gameObject.SetActive(false);

        // Rim light helps enemy silhouette stand out beside the bunker corner
        var edgeLight = new GameObject("Bunker rim").AddComponent<Light>();
        edgeLight.transform.position = new Vector3(1.05f, 2.25f, 10.6f);
        edgeLight.range = 4.6f;
        edgeLight.intensity = 3.8f;
        edgeLight.color = new Color(1f, .72f, .42f);
        foe.position = new Vector3(2.35f, .02f, 11.65f);
        me.position = new Vector3(-1.68f, -.28f, -.65f);

        // Ambient diagonal battlefield tracers (bright white-gold cores matching video feel)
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

        // Dedicated incoming enemy suppression tracer streak
        incomingTracer = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(2.4f, .085f, .085f), new Color(1f, .45f, .2f));
        var incMat = new Material(tMat);
        incMat.SetColor("_BaseColor", new Color(1f, .62f, .28f, 1f));
        incMat.SetColor("_EmissionColor", new Color(5.2f, 1.8f, .45f, 1f));
        incomingTracer.GetComponent<Renderer>().sharedMaterial = incMat;
        incomingTracer.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        incomingTracer.gameObject.SetActive(false);

        flash = Shape(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .16f, Color.yellow);
        var flashRenderer = flash.GetComponent<Renderer>();
        var flashMat = new Material(tMat);
        flashMat.SetColor("_EmissionColor", new Color(4.8f, 2.9f, 1.0f, 1f));
        flashRenderer.sharedMaterial = flashMat;
        flashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // First-person rifle, shown only while zoomed.
        gun = LoadModel("Rifle", cam.transform);
        AddDistanceMesh(gun, "Rifle", .32f);
    }

    void ResetRound(float seconds)
    {
        duration = left = seconds;
        score = streak = 0;
        health = enemyHealth = 100;
        ammo = MagazineSize;
        reloadEnd = staggerEnd = flashEnd = 0f;
        damageFlash = nearMissFlash = hitMarkerTimer = recoilKick = shakeAmt = 0f;
        incomingProgress = -1f;
        lastRank = -1;
        holding = zoomToggle = zoom = virtualDuck = false;
        hasFiredOnce = false;
        enemyLaneAlt = false;
        for (int i = 0; i < virtualPad.Length; i++) virtualPad[i] = false;
        move = lift = 0f;
        peekStart = Time.time + 1.1f;
        peekEnd = peekStart + 1.65f;
        fake = glintPlayedThisPeek = enemyShotThisPeek = false;
        popupQueue.Clear();
        foe.position = new Vector3(2.35f, .02f, 11.65f);
        if (enemyGlint != null) enemyGlint.gameObject.SetActive(false);
        if (incomingTracer != null) incomingTracer.gameObject.SetActive(false);
        aimAmount = 0f;
        aimScreenPos = new Vector2(Screen.width * .5f, Screen.height * .5f);
        message = "Wait for the peek — aim for the head!";
    }

    void NextPeek()
    {
        float p = state == GameState.Play ? 1f - left / duration : 0f;
        fake = Random.value < .32f;
        enemyLaneAlt = Random.value < .38f;
        peekStart = Time.time + Random.Range(.55f, 1.55f) * (1f - p * .35f);
        peekEnd = peekStart + (fake ? .48f : Mathf.Lerp(1.65f, 1.05f, p));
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
        if (state != GameState.Play || enemyShotThisPeek || fake) return;
        enemyShotThisPeek = true;
        if (sfx != null) sfx.PlayEnemyShot();

        // Launch visible incoming suppression streak toward player brick cover
        incomingFrom = foe.position + new Vector3(0f, 1.42f, 0f);
        bool ducked = IsDuckActive;
        incomingTo = ducked ? new Vector3(-1.35f, .92f, -.25f) : cam.transform.position + cam.transform.forward * .9f;
        incomingProgress = 0f;
        if (incomingTracer != null) incomingTracer.gameObject.SetActive(true);

        if (ducked)
        {
            nearMissFlash = .85f;
            shakeAmt = Mathf.Max(shakeAmt, .45f);
            if (sfx != null) sfx.PlayRicochet();
            SpawnPopup("RICOCHET!", new Color(.95f, .82f, .45f), new Vector3(-1.1f, 1.2f, .3f));
            message = "Nice duck! Safe behind cover";
        }
        else
        {
            ApplyPlayerHit("SUPPRESSED! DUCK (HOLD SPACE)");
        }
    }

    void ApplyPlayerHit(string reason)
    {
        streak = 0;
        health -= 20;
        damageFlash = 1f;
        shakeAmt = 1.0f;
        staggerEnd = Time.time + .65f;
        if (sfx != null) sfx.PlayDamage();
        message = reason;
        SpawnPopup("STREAK RESET", new Color(1f, .38f, .32f), cam.transform.position + cam.transform.forward * 4f + Vector3.up * .4f);
        if (health <= 0)
        {
            // Fixed-length scoring: no early death, brief stagger + refill so every run finishes full clock.
            health = 100;
            staggerEnd = Time.time + 1.0f;
            message = "STAGGERED — RECOVER & KEEP GOING";
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        damageFlash = Mathf.MoveTowards(damageFlash, 0f, dt * 2.4f);
        nearMissFlash = Mathf.MoveTowards(nearMissFlash, 0f, dt * 3.4f);
        hitMarkerTimer = Mathf.MoveTowards(hitMarkerTimer, 0f, dt * 4.5f);
        recoilKick = Mathf.MoveTowards(recoilKick, 0f, dt * 6.5f);
        shakeAmt = Mathf.MoveTowards(shakeAmt, 0f, dt * 3.2f);

        Wind();
        UpdateBeachDiorama();

        // Update incoming enemy suppression tracer flight
        if (incomingProgress >= 0f && incomingTracer != null)
        {
            incomingProgress += dt * 5.8f;
            Vector3 p = Vector3.Lerp(incomingFrom, incomingTo, incomingProgress);
            incomingTracer.position = p;
            incomingTracer.LookAt(incomingTo);
            incomingTracer.Rotate(0f, 90f, 0f);
            if (incomingProgress >= 1f)
            {
                incomingProgress = -1f;
                incomingTracer.gameObject.SetActive(false);
            }
        }

        // Track aim screen coordinate smoothly
        var pointer = Pointer.current;
        if (pointer != null)
        {
            Vector2 pPos = pointer.position.ReadValue();
            if (pPos.x > 0 && pPos.y > 0 && pPos.x < Screen.width && pPos.y < Screen.height)
                aimScreenPos = pPos;
        }

        // Enemy peek motion (2 lanes: bunker corner + slightly forward beach flank)
        if (Time.time >= peekEnd)
        {
            if (state == GameState.Play && !fake && !enemyShotThisPeek && Time.time >= peekStart)
                TriggerEnemySuppression();
            NextPeek();
        }
        float targetX = PeekActive ? (fake ? 1.28f : (enemyLaneAlt ? .18f : .62f)) : 2.35f;
        float targetZ = PeekActive && !fake && enemyLaneAlt ? 10.6f : 11.65f;
        var f = foe.position;
        f.x = Mathf.Lerp(f.x, targetX, dt * 18f);
        f.z = Mathf.Lerp(f.z, targetZ, dt * 12f);
        foe.position = f;
        foe.rotation = Quaternion.Euler(0, 205f, 0);

        // Red glint danger telegraph right before enemy fires suppression burst
        bool telegraph = IsDangerTelegraph;
        if (enemyGlint != null)
        {
            enemyGlint.gameObject.SetActive(telegraph);
            if (telegraph)
            {
                float s = .20f + Mathf.PingPong(Time.time * 18f, .18f);
                enemyGlint.localScale = Vector3.one * s;
                if (!glintPlayedThisPeek)
                {
                    glintPlayedThisPeek = true;
                    if (sfx != null) sfx.PlayGlint();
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

        var keys = Keyboard.current;
        if (state == GameState.Attract)
        {
            zoom = false;
            Pose(false, true, 0);
            if (keys != null && keys.enterKey.wasPressedThisFrame) Begin(BoothSeconds);
            return;
        }
        if (state == GameState.Score)
        {
            zoom = false;
            Pose(false, true, 0);
            if (Time.time - stateTime > 10f) state = GameState.Attract;
            return;
        }

        left = Mathf.Max(0, left - Time.unscaledDeltaTime);
        if (left <= 0)
        {
            holding = false;
            Finish();
            return;
        }

        bool a = virtualPad[0] || (keys != null && keys.aKey.isPressed);
        bool d = virtualPad[3] || (keys != null && keys.dKey.isPressed);
        bool press = pointer != null && pointer.press.wasPressedThisFrame;
        bool overUi = IsPointerOverUi();

        if (keys != null && keys.zKey.wasPressedThisFrame) zoomToggle = !zoomToggle;
        if (keys != null && keys.rKey.wasPressedThisFrame) Reload();

        // Space holds to duck; releasing Space pops up and fires cleanly at target/crosshair
        bool spaceDown = keys != null && keys.spaceKey.wasPressedThisFrame;
        bool spaceUp = keys != null && keys.spaceKey.wasReleasedThisFrame;
        if (spaceDown && reloadEnd == 0 && ammo > 0 && !IsStaggered) holding = true;
        if (holding && spaceUp)
        {
            holding = false;
            Fire(false);
        }

        // Left-Click / Tap directly fires at aim crosshair!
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
        move = Mathf.Clamp(move + ((d ? 1 : 0) - (a ? 1 : 0)) * dt * 1.6f, -.45f, .42f);
        Pose(!duckNow, duckNow, (d ? 1 : 0) - (a ? 1 : 0));
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            holding = virtualDuck = false;
            for (int i = 0; i < virtualPad.Length; i++) virtualPad[i] = false;
        }
    }

    void Begin(float seconds)
    {
        ResetRound(seconds);
        state = GameState.Play;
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
        if (state != GameState.Play || ammo <= 0 || reloadEnd > 0 || Time.time < flashEnd || IsStaggered) return;
        hasFiredOnce = true;
        ammo = Mathf.Max(0, ammo - 1);
        flashEnd = Time.time + .20f;
        recoilKick = 1.0f;
        shakeAmt = Mathf.Max(shakeAmt, .28f);
        if (sfx != null) sfx.PlayShot();

        bool hitBody = false;
        bool headshot = false;
        Vector3 hitWorld = foe.position + Vector3.up * 1.3f;

        if (PeekActive && !fake)
        {
            if (usePointerRay)
            {
                Ray ray = cam.ScreenPointToRay(aimScreenPos);
                if (Physics.Raycast(ray, out RaycastHit hit, 60f))
                {
                    if (hit.collider.gameObject.name == "EnemyHead") { hitBody = headshot = true; hitWorld = hit.point; }
                    else if (hit.collider.gameObject.name == "EnemyBody") { hitBody = true; hitWorld = hit.point; }
                }
                else
                {
                    // Generous booth-friendly angular check when crosshair is close to peeking enemy
                    Vector3 enemyScreen = cam.WorldToScreenPoint(foe.position + Vector3.up * 1.25f);
                    float dist = Vector2.Distance(aimScreenPos, new Vector2(enemyScreen.x, enemyScreen.y));
                    if (enemyScreen.z > 0f && dist < Screen.height * .16f)
                    {
                        hitBody = true;
                        Vector3 headScreen = cam.WorldToScreenPoint(foe.position + Vector3.up * 1.56f);
                        headshot = Vector2.Distance(aimScreenPos, new Vector2(headScreen.x, headScreen.y)) < Screen.height * .065f;
                    }
                }
            }
            else
            {
                // Keyboard Space-release quick-fire rewards clean peek timing
                hitBody = true;
                headshot = Random.value < .28f;
            }
        }

        if (hitBody)
        {
            streak++;
            int basePts = headshot ? 180 : 100;
            int gain = basePts * Mathf.Min(streak, 5) * (left < 15f ? 2 : 1);
            score += gain;
            enemyHealth -= headshot ? 50 : 25;
            hitMarkerTimer = 1f;
            hitMarkerCrit = headshot;
            if (sfx != null) sfx.PlayHit(headshot);
            SpawnPopup(headshot ? $"HEADSHOT! +{gain}" : $"+{gain}", headshot ? new Color(1f, .36f, .24f) : new Color(.98f, .88f, .52f), hitWorld + Vector3.up * .25f);
            message = headshot ? $"HEADSHOT! STREAK {streak}" : $"HIT! STREAK {streak}";

            if (enemyHealth <= 0)
            {
                enemyHealth = 100;
                score += 250;
                if (sfx != null) sfx.PlayEnemyDown();
                SpawnPopup("ENEMY DOWN! +250", new Color(1f, .78f, .28f), foe.position + Vector3.up * 1.9f);
                message = "ENEMY DOWN! +250";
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
            message = "Missed — wait for full peek!";
            SpawnPopup("MISS", new Color(.78f, .82f, .86f), cam.transform.position + cam.transform.forward * 5f);
        }

        if (ammo <= 0) message += " • RELOAD (R)";
    }

    string BoardKey => BoardKeyFor(duration);
    string BoardKeyFor(float seconds) => "top" + Mathf.RoundToInt(seconds);

    Board LoadBoard(string key)
    {
        var board = JsonUtility.FromJson<Board>(PlayerPrefs.GetString(key, "{}"));
        return board?.scores == null ? new Board() : board;
    }

    void Finish()
    {
        var board = LoadBoard(BoardKey);
        board.scores.Add(score);
        board.scores.Sort((x, y) => y.CompareTo(x));
        lastRank = board.scores.IndexOf(score);
        if (board.scores.Count > 5) board.scores.RemoveRange(5, board.scores.Count - 5);
        if (lastRank >= 5) lastRank = -1;
        PlayerPrefs.SetString(BoardKey, JsonUtility.ToJson(board));
        PlayerPrefs.Save();
        state = GameState.Score;
        stateTime = Time.time;
    }

    void OnGUI()
    {
        if (hud != null) return;
    }
}
