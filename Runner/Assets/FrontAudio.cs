using UnityEngine;

public class FrontAudio : MonoBehaviour
{
    AudioSource sfx, ambient;
    AudioClip[] shotClips, enemyShotClips;
    AudioClip hitClip, headClip, ricochetClip, reloadStartClip, reloadDoneClip, glintClip, damageClip, downClip, windClip;

    void Awake()
    {
        InitAudio();
    }

    void EnsureReady()
    {
        if (sfx == null || ambient == null || shotClips == null || shotClips.Length == 0 || shotClips[0] == null)
            InitAudio();
    }

    void InitAudio()
    {
        if (sfx == null)
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            sfx.volume = 1f;
        }
        if (ambient == null)
        {
            ambient = gameObject.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.loop = true;
            ambient.spatialBlend = 0f;
            ambient.volume = .20f;
        }

        // 3 distinct layered rifle crack + coastal slapback echo variants
        shotClips = new[]
        {
            MakeRifleShot("player_shot_0", 44100, .46f, 1.0f, 165f, 11),
            MakeRifleShot("player_shot_1", 44100, .46f, 0.96f, 152f, 29),
            MakeRifleShot("player_shot_2", 44100, .46f, 1.03f, 178f, 47)
        };
        enemyShotClips = new[]
        {
            MakeRifleShot("enemy_shot_0", 44100, .34f, .68f, 235f, 71),
            MakeRifleShot("enemy_shot_1", 44100, .34f, .64f, 215f, 93)
        };
        hitClip = MakeTick("hit_tick", 44100, .06f, 920f, 420f);
        headClip = MakeHeadshot("head_ping", 44100, .18f);
        ricochetClip = MakeRicochet("ricochet", 44100, .26f);
        reloadStartClip = MakeClick("reload_out", 44100, .07f, 680f, 380f);
        reloadDoneClip = MakeRack("reload_rack", 44100, .18f);
        glintClip = MakeTick("glint_warn", 44100, .09f, 1480f, 1180f);
        damageClip = MakeThud("damage_thud", 44100, .24f);
        downClip = MakeDown("enemy_down", 44100, .32f);
        windClip = MakeWindAndBattle("beach_wind", 22050, 4.0f);

        ambient.clip = windClip;
        if (!ambient.isPlaying) ambient.Play();
    }

    public void PlayShot()
    {
        EnsureReady();
        var clip = shotClips[Random.Range(0, shotClips.Length)];
        sfx.pitch = Random.Range(.94f, 1.06f);
        sfx.PlayOneShot(clip, .92f);
    }

    public void PlayEnemyShot()
    {
        EnsureReady();
        var clip = enemyShotClips[Random.Range(0, enemyShotClips.Length)];
        sfx.pitch = Random.Range(.92f, 1.08f);
        sfx.PlayOneShot(clip, .50f);
    }

    public void PlayHit(bool headshot)
    {
        EnsureReady();
        sfx.pitch = 1f;
        sfx.PlayOneShot(headshot ? headClip : hitClip, headshot ? .85f : .68f);
    }

    public void PlayRicochet()
    {
        EnsureReady();
        sfx.pitch = Random.Range(.9f, 1.15f);
        sfx.PlayOneShot(ricochetClip, .52f);
    }

    public void PlayReloadStart() { EnsureReady(); sfx.pitch = 1f; sfx.PlayOneShot(reloadStartClip, .65f); }
    public void PlayReloadDone() { EnsureReady(); sfx.pitch = 1f; sfx.PlayOneShot(reloadDoneClip, .72f); }
    public void PlayGlint() { EnsureReady(); sfx.pitch = 1f; sfx.PlayOneShot(glintClip, .44f); }
    public void PlayDamage() { EnsureReady(); sfx.pitch = 1f; sfx.PlayOneShot(damageClip, .78f); }
    public void PlayEnemyDown() { EnsureReady(); sfx.pitch = 1f; sfx.PlayOneShot(downClip, .72f); }

    static AudioClip MakeRifleShot(string name, int sr, float dur, float punch, float baseFreq, int seed)
    {
        var rng = new System.Random(seed);
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float phase = 0f;
        float lp = 0f, hpPrev = 0f, bp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp = lp * .62f + w * .38f;
            float hp = w - hpPrev;
            hpPrev = w * .72f + hpPrev * .28f;
            float crackEnv = Mathf.Exp(-t * 140f) * (1f + Mathf.Exp(-t * 480f) * 1.4f);
            float crack = (hp * .68f + w * .45f) * crackEnv;

            float bodyFreq = Mathf.Lerp(baseFreq, 44f, Mathf.Clamp01(t / .09f));
            phase += 2f * Mathf.PI * bodyFreq / sr;
            float bodyEnv = Mathf.Exp(-t * 22f);
            float boom = (Mathf.Sin(phase) + Mathf.Sin(phase * 2.1f) * .25f) * bodyEnv * .78f;

            bp = bp * .84f + lp * .16f;
            float roarEnv = Mathf.Exp(-t * 19f) + .26f * Mathf.Exp(-t * 6.5f);
            float roar = bp * roarEnv * 1.65f;

            float bolt = Mathf.Sin(2f * Mathf.PI * 1680f * t) * Mathf.Exp(-Mathf.Abs(t - .012f) * 260f) * .16f;

            float echo1 = t > .078f ? Mathf.Exp(-(t - .078f) * 11f) * (bp * .72f) : 0f;
            float echo2 = t > .172f ? Mathf.Exp(-(t - .172f) * 7.5f) * (bp * .42f) : 0f;

            float raw = (crack * 1.05f + boom + roar + bolt + echo1 + echo2) * punch;
            d[i] = (float)System.Math.Tanh(raw * 1.45f) * .94f;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeTick(string name, int sr, float dur, float f0, float f1)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(f0, f1, Mathf.Clamp01(t));
            phase += 2f * Mathf.PI * f / sr;
            d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 4.0f) * .68f;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeHeadshot(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 18f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * 1960f * t) * .5f + Mathf.Sin(2f * Mathf.PI * 3140f * t) * .35f + (Random.value * 2f - 1f) * .18f * Mathf.Exp(-t * 55f)) * env;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeRicochet(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float f = 2600f * Mathf.Exp(-t * 7.2f) + 650f;
            phase += 2f * Mathf.PI * f / sr;
            d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 12f) * .56f;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeClick(string name, int sr, float dur, float f0, float f1)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 65f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * f0 * t) * .45f + (Random.value * 2f - 1f) * .45f + Mathf.Sin(2f * Mathf.PI * f1 * t) * .2f) * env;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeRack(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float a = Mathf.Exp(-Mathf.Abs(t - .025f) * 90f);
            float b = Mathf.Exp(-Mathf.Abs(t - .105f) * 80f);
            float clack = (Random.value * 2f - 1f) * .55f + Mathf.Sin(2f * Mathf.PI * 1120f * t) * .35f;
            d[i] = Mathf.Clamp(clack * (a + b), -1f, 1f);
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeThud(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            phase += 2f * Mathf.PI * Mathf.Lerp(115f, 36f, t / dur) / sr;
            d[i] = Mathf.Clamp((Mathf.Sin(phase) * .9f + (Random.value * 2f - 1f) * .35f) * Mathf.Exp(-t * 14f), -1f, 1f);
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeDown(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float f = t < .1f ? 520f : 780f;
            d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 10f) * .48f;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeWindAndBattle(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float lp = 0f, surfLp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float w = Random.value * 2f - 1f;
            lp = lp * .965f + w * .035f;
            surfLp = surfLp * .985f + w * .015f;
            float swell = .55f + .45f * Mathf.Sin(2f * Mathf.PI * t / dur);
            float surf = Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * t / dur + 1.2f), 2f);
            float distBoom = t > 2.0f ? Mathf.Exp(-(t - 2.0f) * 3.8f) * Mathf.Sin(2f * Mathf.PI * 48f * t) * .28f : 0f;
            d[i] = Mathf.Clamp(lp * swell * 1.8f + surfLp * surf * 2.2f + distBoom, -1f, 1f);
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip BuildClip(string name, float[] data, int sr)
    {
        var clip = AudioClip.Create(name, data.Length, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
