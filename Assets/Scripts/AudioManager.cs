using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Custom Audio Clips (Optional — Synthesized if Null)")]
    [SerializeField] private AudioClip keyPickupClip;
    [SerializeField] private AudioClip bonusPickupClip;
    [SerializeField] private AudioClip doorUnlockClip;
    [SerializeField] private AudioClip hazardHitClip;
    [SerializeField] private AudioClip levelWinClip;
    [SerializeField] private AudioClip uiClickClip;
    [SerializeField] private AudioClip backgroundMusicClip;

    [Header("Volume Settings")]
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.2f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.65f;

    private AudioSource musicSource;
    private AudioSource sfxSource;
    private bool isPausedDucked;

    private const int SampleRate = 44100;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.volume = musicVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = sfxVolume;

        EnsureSynthesizedClips();
    }

    private void Start()
    {
        if (backgroundMusicClip != null && !musicSource.isPlaying)
        {
            musicSource.clip = backgroundMusicClip;
            musicSource.volume = isPausedDucked ? musicVolume * 0.35f : musicVolume;
            musicSource.Play();
        }
    }

    public void PlayKeyPickup()
    {
        PlaySfx(keyPickupClip, Random.Range(0.95f, 1.06f));
    }

    public void PlayBonusPickup()
    {
        PlaySfx(bonusPickupClip, Random.Range(0.96f, 1.08f));
    }

    public void PlayDoorUnlock()
    {
        PlaySfx(doorUnlockClip, 1f);
    }

    public void PlayHazardHit()
    {
        PlaySfx(hazardHitClip, 1f);
    }

    public void PlayWin()
    {
        PlaySfx(levelWinClip, 1f);
    }

    public void PlayUIClick()
    {
        PlaySfx(uiClickClip, 1f, 0.7f);
    }

    public void SetPaused(bool paused)
    {
        isPausedDucked = paused;
        if (musicSource != null)
        {
            musicSource.volume = paused ? musicVolume * 0.35f : musicVolume;
        }
    }

    public void SetMusicVolume(float volume)
    {
        musicVolume = Mathf.Clamp01(volume);
        if (musicSource != null)
        {
            musicSource.volume = isPausedDucked ? musicVolume * 0.35f : musicVolume;
        }
    }

    public void SetSfxVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        if (sfxSource != null)
        {
            sfxSource.volume = sfxVolume;
        }
    }

    private void PlaySfx(AudioClip clip, float pitch, float scale = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, sfxVolume * scale);
    }

    private void EnsureSynthesizedClips()
    {
        if (keyPickupClip == null)
        {
            // Яскравий, приємний сигнал підбору ключа (880 -> 1320 Hz)
            keyPickupClip = CreateSweepClip("SFX_KeyPickup", 0.16f, 880f, 1320f, 0.55f, false);
        }

        if (bonusPickupClip == null)
        {
            bonusPickupClip = CreateSweepClip("SFX_BonusPickup", 0.11f, 1046.5f, 1568f, 0.45f, false);
        }

        if (doorUnlockClip == null)
        {
            // Звук відмикання важких дверей (механічний басовий імпульс + акорд відкриття)
            doorUnlockClip = CreateDoorUnlockClip();
        }

        if (hazardHitClip == null)
        {
            // Попереджувальний тривожний сигнал при зіткненні з ворогом або пасткою
            hazardHitClip = CreateSweepClip("SFX_HazardHit", 0.28f, 340f, 110f, 0.65f, true);
        }

        if (levelWinClip == null)
        {
            // Переможний мажорний тризвук (C5 - E5 - G5 - C6)
            levelWinClip = CreateArpeggioClip("SFX_LevelWin", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.5f);
        }

        if (uiClickClip == null)
        {
            uiClickClip = CreateSweepClip("SFX_UIClick", 0.035f, 700f, 420f, 0.35f, false);
        }

        if (backgroundMusicClip == null)
        {
            // Легкий ритмічний аркадний синтезаторний луп на тлі
            backgroundMusicClip = CreateArcadeLoopClip();
        }
    }

    private static AudioClip CreateSweepClip(string clipName, float duration, float startHz, float endHz, float amplitude, bool gritty)
    {
        int sampleCount = Mathf.Max(256, Mathf.RoundToInt(duration * SampleRate));
        float[] samples = new float[sampleCount];
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float freq = Mathf.Lerp(startHz, endHz, t);
            phase += 2f * Mathf.PI * freq / SampleRate;

            float wave = Mathf.Sin(phase);
            if (gritty)
            {
                wave = Mathf.Sign(wave) * 0.6f + Mathf.Sin(phase * 0.5f) * 0.4f;
            }

            float decay = 1f - t * 0.75f;
            samples[i] = wave * amplitude * decay * EnvelopeFade(i, sampleCount);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateDoorUnlockClip()
    {
        float duration = 0.42f;
        int sampleCount = Mathf.RoundToInt(duration * SampleRate);
        float[] samples = new float[sampleCount];
        float p1 = 0f;
        float p2 = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float time = (float)i / SampleRate;
            float f1 = time < 0.14f ? 130.81f : 261.63f;
            float f2 = time < 0.14f ? 196.00f : 392.00f;
            p1 += 2f * Mathf.PI * f1 / SampleRate;
            p2 += 2f * Mathf.PI * f2 / SampleRate;

            float clunk = time < 0.06f ? Mathf.Sin(time * 900f) * (1f - time / 0.06f) * 0.5f : 0f;
            float chord = (Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.45f) * (1f - (float)i / sampleCount * 0.65f);
            samples[i] = Mathf.Clamp((clunk + chord) * 0.55f * EnvelopeFade(i, sampleCount), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("SFX_DoorUnlock", sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateArpeggioClip(string clipName, float[] notes, float noteDuration, float amplitude)
    {
        int noteSamples = Mathf.Max(256, Mathf.RoundToInt(noteDuration * SampleRate));
        int totalSamples = noteSamples * notes.Length;
        float[] samples = new float[totalSamples];
        float phase = 0f;

        for (int n = 0; n < notes.Length; n++)
        {
            float freq = notes[n];
            int offset = n * noteSamples;
            for (int i = 0; i < noteSamples; i++)
            {
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = EnvelopeFade(i, noteSamples) * (1f - (float)i / noteSamples * 0.35f);
                samples[offset + i] = (Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f) * amplitude * env;
            }
        }

        AudioClip clip = AudioClip.Create(clipName, totalSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateArcadeLoopClip()
    {
        // 16 кроків по 0.22с (~3.52с безшовний аркадний цикл у ля-мінорі)
        float[] melody =
        {
            220.00f, 261.63f, 329.63f, 261.63f,
            293.66f, 349.23f, 440.00f, 349.23f,
            196.00f, 246.94f, 293.66f, 246.94f,
            164.81f, 220.00f, 329.63f, 246.94f
        };

        float stepDuration = 0.22f;
        int stepSamples = Mathf.RoundToInt(stepDuration * SampleRate);
        int totalSamples = stepSamples * melody.Length;
        float[] samples = new float[totalSamples];

        float leadPhase = 0f;
        float bassPhase = 0f;

        for (int s = 0; s < melody.Length; s++)
        {
            float leadFreq = melody[s];
            float bassFreq = melody[(s / 4) * 4] * 0.5f;
            int baseIdx = s * stepSamples;

            for (int i = 0; i < stepSamples; i++)
            {
                float t = (float)i / stepSamples;
                leadPhase += 2f * Mathf.PI * leadFreq / SampleRate;
                bassPhase += 2f * Mathf.PI * bassFreq / SampleRate;

                float leadEnv = Mathf.Clamp01(1f - t * 0.85f) * EnvelopeFade(i, stepSamples);
                float bassEnv = Mathf.Clamp01(1f - t * 0.5f) * EnvelopeFade(i, stepSamples);

                float sample = Mathf.Sin(leadPhase) * 0.22f * leadEnv + Mathf.Sin(bassPhase) * 0.28f * bassEnv;
                samples[baseIdx + i] = sample;
            }
        }

        AudioClip clip = AudioClip.Create("BGM_ArcadeMazeLoop", totalSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float EnvelopeFade(int sampleIndex, int totalSamples)
    {
        int fadeSamples = Mathf.Min(Mathf.RoundToInt(0.005f * SampleRate), totalSamples / 4);
        if (fadeSamples <= 1) return 1f;

        if (sampleIndex < fadeSamples)
        {
            return (float)sampleIndex / fadeSamples;
        }

        int remaining = totalSamples - 1 - sampleIndex;
        if (remaining < fadeSamples)
        {
            return (float)remaining / fadeSamples;
        }

        return 1f;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
