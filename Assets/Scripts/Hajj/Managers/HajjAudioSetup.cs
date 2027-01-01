using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configure automatiquement l'audio au lancement de la scene HajjTawaf_XR :
/// - Garantit un seul AudioListener actif et non mis en pause.
/// - Charge et boucle automatiquement le premier fichier audio place dans Assets/Resources/Audio/.
/// - Fournit un petit controle Son ON/OFF + Test pour verifier immediatement la sortie audio.
/// </summary>
public sealed class HajjAudioSetup : MonoBehaviour
{
    private const string AudioResourcesFolder = "Audio";

    private AudioSource _ambienceSource;
    private AudioSource _sfxSource;
    private AudioClip _testToneClip;
    private bool _isMuted;
    private float _volume = 0.65f;

    public static HajjAudioSetup Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAudioConfigured()
    {
        if (Instance != null || FindAnyObjectByType<HajjAudioSetup>() != null)
        {
            return;
        }

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName != "HajjTawaf_XR" && sceneName != "SampleScene")
        {
            return;
        }

        GameObject go = new GameObject("HajjAudioManager");
        go.AddComponent<HajjAudioSetup>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ConfigureAudioListener();
        ConfigureAudioSources();
        TryLoadAndPlayAmbience();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (_testToneClip != null)
        {
            Destroy(_testToneClip);
            _testToneClip = null;
        }
    }

    public void SetMuted(bool muted)
    {
        _isMuted = muted;
        AudioListener.volume = _isMuted ? 0f : 1f;
        if (_ambienceSource != null)
        {
            _ambienceSource.mute = _isMuted;
        }

        if (_sfxSource != null)
        {
            _sfxSource.mute = _isMuted;
        }
    }

    public void SetVolume(float volume)
    {
        _volume = Mathf.Clamp01(volume);
        if (_ambienceSource != null)
        {
            _ambienceSource.volume = _volume;
        }
    }

    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null || _sfxSource == null || _isMuted)
        {
            return;
        }

        _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    public void PlayTestSound()
    {
        if (_sfxSource == null)
        {
            return;
        }

        if (_isMuted)
        {
            SetMuted(false);
        }

        if (_testToneClip == null)
        {
            _testToneClip = CreateSoftTestTone();
        }

        _sfxSource.PlayOneShot(_testToneClip, 0.55f);
    }

    private void ConfigureAudioListener()
    {
        AudioListener.pause = false;
        AudioListener.volume = 1f;

        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        if (listeners.Length == 0)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.gameObject.AddComponent<AudioListener>();
            }
            else
            {
                gameObject.AddComponent<AudioListener>();
            }

            return;
        }

        // Conserve un seul AudioListener actif (priorite a la camera principale)
        AudioListener preferred = null;
        Camera cam = Camera.main;
        if (cam != null)
        {
            preferred = cam.GetComponent<AudioListener>();
        }

        if (preferred == null)
        {
            preferred = listeners[0];
        }

        for (int i = 0; i < listeners.Length; i++)
        {
            listeners[i].enabled = listeners[i] == preferred;
        }
    }

    private void ConfigureAudioSources()
    {
        _ambienceSource = gameObject.AddComponent<AudioSource>();
        _ambienceSource.playOnAwake = false;
        _ambienceSource.loop = true;
        _ambienceSource.spatialBlend = 0f;
        _ambienceSource.volume = _volume;

        _sfxSource = gameObject.AddComponent<AudioSource>();
        _sfxSource.playOnAwake = false;
        _sfxSource.loop = false;
        _sfxSource.spatialBlend = 0f;
        _sfxSource.volume = 1f;
    }

    private void TryLoadAndPlayAmbience()
    {
        AudioClip[] clips = Resources.LoadAll<AudioClip>(AudioResourcesFolder);
        if (clips == null || clips.Length == 0)
        {
            Debug.Log(
                "[HajjAudioSetup] Audio pret. Deposez un fichier Talbiyah (.mp3/.wav, ex: talbiyah.mp3) dans Assets/Resources/Audio/ pour que les pelerins autour de la Kaaba disent : « لبيك اللهم لبيك إن الحمد والنعمة لك والملك لا شريك لك ».",
                this);
            return;
        }

        // Priorite a un fichier Talbiyah s'il y en a plusieurs
        AudioClip selected = clips[0];
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null)
            {
                continue;
            }

            string lower = clips[i].name.ToLowerInvariant();
            if (lower.Contains("talbi") || lower.Contains("labba") || lower.Contains("labeik") || lower.Contains("hajj"))
            {
                selected = clips[i];
                break;
            }
        }

        // Positionne le son 3D au centre de la foule en Tawaf (autour de la Kaaba)
        GameObject kaabaObj = GameObject.Find("Kaaba (bloc de demonstration)");
        if (kaabaObj != null)
        {
            transform.position = kaabaObj.transform.position + Vector3.up * 1.8f;
            _ambienceSource.spatialBlend = 1f;
            _ambienceSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _ambienceSource.minDistance = 5f;
            _ambienceSource.maxDistance = 36f;
            _ambienceSource.volume = 0.85f;
        }
        else
        {
            _ambienceSource.spatialBlend = 0f;
            _ambienceSource.volume = _volume;
        }

        _ambienceSource.clip = selected;
        _ambienceSource.loop = true;
        _ambienceSource.Play();
        Debug.Log($"[HajjAudioSetup] Talbiyah 3D active autour de la Kaaba : {selected.name}", this);
    }

    private static AudioClip CreateSoftTestTone()
    {
        const int sampleRate = 44100;
        const float duration = 0.28f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Clamp01(t / 0.015f) * Mathf.Clamp01((duration - t) / 0.08f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.35f * env;
        }

        AudioClip clip = AudioClip.Create("Hajj_Audio_TestTone", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnGUI()
    {
        Rect boxRect = new Rect(14f, 14f, 206f, 56f);
        GUI.Box(boxRect, "Audio");

        if (GUI.Button(new Rect(24f, 36f, 92f, 24f), _isMuted ? "Son : OFF" : "Son : ON"))
        {
            SetMuted(!_isMuted);
        }

        if (GUI.Button(new Rect(122f, 36f, 88f, 24f), "Test son"))
        {
            PlayTestSound();
        }
    }
}
