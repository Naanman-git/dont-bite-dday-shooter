using UnityEngine;

public class FrontAudio : MonoBehaviour
{
    AudioSource sfx, ambient;
    AudioClip shotClip, enemyShotClip, hitClip, headClip, ricochetClip, reloadStartClip, reloadDoneClip, glintClip, damageClip, downClip, windClip;

    void Awake()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;

        ambient = gameObject.AddComponent<AudioSource>();
        ambient.playOnAwake = false;
        ambient.loop = true;
        ambient.volume = .16f;

        shotClip = MakeGunshot("player_shot", 44100, .22f, 1.0f, 145f);
        enemyShotClip = MakeGunshot("enemy_shot", 44100, .14f, .72f, 220f);
        hitClip = MakeTick("hit_tick", 44100, .06f, 920f, 420f);
        headClip = MakeHeadshot("head_ping", 44100, .18f);
        ricochetClip = MakeRicochet("ricochet", 44100, .26f);
        reloadStartClip = MakeClick("reload_out", 44100, .07f, 680f, 380f);
        reloadDoneClip = MakeRack("reload_rack", 44100, .18f);
        glintClip = MakeTick("glint_warn", 44100, .09f, 1480f, 1180f);
        damageClip = MakeThud("damage_thud", 44100, .24f);
        downClip = MakeDown("enemy_down", 44100, .32f);
        windClip = MakeWind("beach_wind", 22050, 2.5f);

        ambient.clip = windClip;
        ambient.Play();
    }

    public void PlayShot() => sfx.PlayOneShot(shotClip, .62f);
    public void PlayEnemyShot() => sfx.PlayOneShot(enemyShotClip, .38f);
    public void PlayHit(bool headshot) => sfx.PlayOneShot(headshot ? headClip : hitClip, headshot ? .72f : .58f);
    public void PlayRicochet() => sfx.PlayOneShot(ricochetClip, .42f);
    public void PlayReloadStart() => sfx.PlayOneShot(reloadStartClip, .55f);
    public void PlayReloadDone() => sfx.PlayOneShot(reloadDoneClip, .62f);
    public void PlayGlint() => sfx.PlayOneShot(glintClip, .36f);
    public void PlayDamage() => sfx.PlayOneShot(damageClip, .68f);
    public void PlayEnemyDown() => sfx.PlayOneShot(downClip, .62f);

    static AudioClip MakeGunshot(string name, int sr, float dur, float punch, float baseFreq)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 24f);
            float lowEnv = Mathf.Exp(-t * 16f);
            phase += 2f * Mathf.PI * Mathf.Lerp(baseFreq, 42f, t / dur) / sr;
            float noise = (Random.value * 2f - 1f) * env;
            float thump = Mathf.Sin(phase) * lowEnv * .85f;
            d[i] = Mathf.Clamp((noise * .8f + thump) * punch, -1f, 1f);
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
            float t = i / (float)dur / sr;
            float f = Mathf.Lerp(f0, f1, Mathf.Clamp01(t));
            phase += 2f * Mathf.PI * f / sr;
            d[i] = Mathf.Sin(phase) * Mathf.Exp(-i / (n * .26f)) * .65f;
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
            // Crisp metallic helmet "dink"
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
            d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 12f) * .52f;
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
            d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 10f) * .45f;
        }
        return BuildClip(name, d, sr);
    }

    static AudioClip MakeWind(string name, int sr, float dur)
    {
        int n = Mathf.RoundToInt(sr * dur);
        var d = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float w = Random.value * 2f - 1f;
            lp = lp * .965f + w * .035f;
            float swell = .55f + .45f * Mathf.Sin(2f * Mathf.PI * t / dur);
            d[i] = lp * swell * 2.2f;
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
