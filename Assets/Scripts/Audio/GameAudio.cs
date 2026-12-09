using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Audio del juego, todo generado por código (estilo chiptune arcade, sin archivos de audio).
///
/// Se crea solo al arrancar y sobrevive a los cambios de escena:
///  - Música: un tema para el menú y otro por ambientación de nivel (jardín, mar, nieve, volcán),
///    elegido según la pared del nivel. Al reiniciar el mismo nivel la música sigue sin cortarse.
///  - Helicóptero: zumbido mecánico suave del rotor en los niveles, algo más fuerte al moverse;
///    se calla en pausa, al perder y al llegar a la meta.
///  - Efectos: trampolín, golpe, explosión, meta, ventana de obstáculos y botones del menú.
///    Golpe, explosión y meta se enganchan solos a PlayerLives y GoalVictory.
/// Los volúmenes son los de Opciones del menú (mismas claves de PlayerPrefs).
/// </summary>
public sealed class GameAudio : MonoBehaviour
{
    private const string MusicVolumeKey = "Kururin.Menu.MusicVolume";
    private const string SfxVolumeKey = "Kururin.Menu.SfxVolume";
    private const int SampleRate = 32000;

    private static GameAudio instance;

    public static float MusicVolume { get; private set; } = 0.32f;
    public static float SfxVolume { get; private set; } = 0.55f;

    /// <summary>Efectos de sonido que otros scripts pueden pedir con GameAudio.Play.</summary>
    public enum Sfx { Bounce, Hit, Explode, Goal, PanelOpen, PanelGo, Hover, Click, CircleClose, CircleOpen }

    private enum Song { None, Menu, Garden, Marine, Snow, Volcano, Night }
    private enum Wave { Pulse12, Pulse25, Pulse50, Bell }

    private readonly Dictionary<Song, AudioClip> songClips = new Dictionary<Song, AudioClip>();
    private AudioSource musicSource;
    private AudioSource rotorSource;
    private AudioSource bladeSource;   // hélices: solo mientras el helicóptero se mueve
    private AudioSource sfxSource;
    private readonly Dictionary<Sfx, AudioClip> sfxClips = new Dictionary<Sfx, AudioClip>();
    private Song currentSong = Song.None;
    private Song targetSong = Song.None;
    private float musicFade = 1f; // 0..1, para cambiar de tema sin corte brusco

    private Transform player;
    private PlayerLives playerLives;
    private GoalVictory goal;
    private Vector3 lastPlayerPosition;
    private float moveAmount;
    private float bladeAmount;

    // ------------------------------------------------------------------ API

    /// <summary>Reproduce un efecto (suena aunque el juego esté en pausa o cambie la escena).</summary>
    public static void Play(Sfx sfx)
    {
        if (instance == null || SfxVolume <= 0.001f)
            return;
        if (!instance.sfxClips.TryGetValue(sfx, out AudioClip clip))
        {
            clip = CreateSfxClip(sfx);
            instance.sfxClips[sfx] = clip;
        }
        instance.sfxSource.PlayOneShot(clip, SfxVolume);
    }

    public static void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
    }

    public static void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
    }

    public static bool MusicMuted => MusicVolume <= 0.001f;
    public static bool SfxMuted => SfxVolume <= 0.001f;

    /// <summary>
    /// Silenciar = poner el volumen a 0 (así el deslizador de Opciones lo muestra igual);
    /// al reactivar se recupera el volumen que había.
    /// </summary>
    public static void ToggleMusic()
    {
        if (MusicMuted)
            SetMusicVolume(PlayerPrefs.GetFloat(MusicVolumeKey + ".BeforeMute", 0.32f));
        else
        {
            PlayerPrefs.SetFloat(MusicVolumeKey + ".BeforeMute", MusicVolume);
            SetMusicVolume(0f);
        }
    }

    public static void ToggleSfx()
    {
        if (SfxMuted)
            SetSfxVolume(PlayerPrefs.GetFloat(SfxVolumeKey + ".BeforeMute", 0.55f));
        else
        {
            PlayerPrefs.SetFloat(SfxVolumeKey + ".BeforeMute", SfxVolume);
            SetSfxVolume(0f);
        }
    }

    // ------------------------------------------------------------------ arranque

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;
        MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.32f);
        SfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 0.55f);
        GameObject host = new GameObject("Game Audio");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<GameAudio>();
    }

    private void Awake()
    {
        musicSource = CreateSource(true);
        rotorSource = CreateSource(true);
        rotorSource.clip = CreateRotorClip();
        bladeSource = CreateSource(true);
        bladeSource.clip = CreateBladeClip();
        sfxSource = CreateSource(false);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this)
            instance = null;
    }

    private AudioSource CreateSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        return source;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayerMovement movement = FindAnyObjectByType<PlayerMovement>();
        player = movement != null ? movement.transform : null;
        playerLives = movement != null ? movement.GetComponent<PlayerLives>() : FindAnyObjectByType<PlayerLives>();
        goal = FindAnyObjectByType<GoalVictory>();
        if (player != null)
            lastPlayerPosition = player.position;
        moveAmount = 0f;
        bladeAmount = 0f;

        // Golpe, explosión y meta: eventos que ya existen (los objetos se destruyen con la escena).
        if (playerLives != null)
        {
            playerLives.LivesChanged += lives => { if (lives > 0) Play(Sfx.Hit); };
            playerLives.Defeated += () => Play(Sfx.Explode);
        }
        if (goal != null)
            goal.Reached += () => Play(Sfx.Goal);

        if (FindAnyObjectByType<Level01HudController>() != null)
            targetSong = LevelSong();
        else if (FindAnyObjectByType<MainMenuController>() != null)
            targetSong = Song.Menu;
        else
            targetSong = Song.None;
    }

    /// <summary>Tema del nivel según su pared (la pone el LevelBuilder según "@theme").</summary>
    private static Song LevelSong()
    {
        foreach (Tilemap map in FindObjectsByType<Tilemap>())
        {
            if (map.name != "Walls")
                continue;
            TileBase[] tiles = new TileBase[map.GetUsedTilesCount()];
            map.GetUsedTilesNonAlloc(tiles);
            foreach (TileBase tile in tiles)
            {
                string name = tile is Tile simple && simple.sprite != null ? simple.sprite.name : "";
                if (name.Contains("Reef")) return Song.Marine;
                if (name.Contains("Ice")) return Song.Snow;
                if (name.Contains("Night")) return Song.Night;
                if (name.Contains("Lava") || name.Contains("Ruby")) return Song.Volcano; // carmesí: la más intensa
            }
        }
        return Song.Garden;
    }

    // ------------------------------------------------------------------ cada frame

    private void Update()
    {
        UpdateMusic();
        UpdateRotor();
    }

    private void UpdateMusic()
    {
        float dt = Time.unscaledDeltaTime;
        if (targetSong != currentSong)
        {
            musicFade = currentSong == Song.None || !musicSource.isPlaying ? 0f : musicFade - dt / 0.35f;
            if (musicFade <= 0f)
            {
                musicFade = 0f;
                currentSong = targetSong;
                musicSource.Stop();
                if (currentSong != Song.None)
                {
                    musicSource.clip = GetSong(currentSong);
                    musicSource.Play();
                }
            }
        }
        else
        {
            musicFade = Mathf.Min(1f, musicFade + dt / 0.5f);
        }

        // En pausa (y en la ventana de obstáculos) la música baja a la mitad.
        float duck = Time.timeScale <= 0f && currentSong != Song.Menu ? 0.5f : 1f;
        musicSource.volume = MusicVolume * musicFade * duck;
    }

    private void UpdateRotor()
    {
        bool active = player != null && Time.timeScale > 0f
                      && (playerLives == null || !playerLives.IsDefeated)
                      && (goal == null || !goal.HasWon)
                      && SfxVolume > 0.001f;
        if (!active)
        {
            if (rotorSource.isPlaying)
                rotorSource.Pause();
            if (bladeSource.isPlaying)
                bladeSource.Pause();
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float speed = (player.position - lastPlayerPosition).magnitude / dt;
        lastPlayerPosition = player.position;
        moveAmount = Mathf.MoveTowards(moveAmount, speed > 0.5f ? 1f : 0f, dt * 4f);

        rotorSource.volume = SfxVolume * Mathf.Lerp(0.3f, 0.38f, moveAmount); // de fondo, pero audible
        rotorSource.pitch = Mathf.Lerp(1f, 1.04f, moveAmount);
        if (!rotorSource.isPlaying)
            rotorSource.Play();

        // Hélices: entran en ~0,15 s al moverse y se apagan en ~0,3 s al parar. Volumen bajo.
        bool moving = speed > 0.5f;
        bladeAmount = Mathf.MoveTowards(bladeAmount, moving ? 1f : 0f, dt / (moving ? 0.15f : 0.3f));
        bladeSource.volume = SfxVolume * 0.18f * bladeAmount;
        bladeSource.pitch = 0.95f + 0.1f * Mathf.Clamp01(speed / 6f);
        if (!bladeSource.isPlaying)
            bladeSource.Play();
    }

    // ------------------------------------------------------------------ música

    private sealed class SongData
    {
        public float Bpm;
        public Wave Lead;
        public string[] Melody;   // 4 compases de 16 semicorcheas: nota, "-" mantener, "." silencio
        public int[] Roots;       // nota MIDI del bajo de cada compás
        public bool[] Minor;      // acorde menor en cada compás (para el arpegio)
        public string Bass;       // 16 pasos: R raíz, O octava, F quinta, . nada
        public string Drums;      // 16 pasos: K bombo, S caja, h charles, . nada
        public bool ArpAlways;    // arpegio también en la primera vuelta
    }

    private static SongData DataFor(Song song)
    {
        switch (song)
        {
            case Song.Menu:
                return new SongData
                {
                    Bpm = 132f, Lead = Wave.Pulse25,
                    Melody = new[]
                    {
                        "G5 - E5 - G5 - C6 - . C6 B5 - C6 - G5 -",
                        "B5 - G5 - B5 - D6 - . D6 C6 - B5 - G5 -",
                        "C6 - A5 - C6 - E6 - . E6 D6 - C6 - A5 -",
                        "A5 - C6 - F6 - E6 - D6 - C6 - B5 - G5 -",
                    },
                    Roots = new[] { 36, 43, 45, 41 }, Minor = new[] { false, false, true, false },
                    Bass = "R.O.R.O.R.O.R.O.", Drums = "K.h.S.h.K.hKS.h.",
                };
            case Song.Marine:
                return new SongData
                {
                    Bpm = 126f, Lead = Wave.Bell,
                    Melody = new[]
                    {
                        "A5 . C6 - . A5 C6 . F6 - - . C6 - A5 -",
                        "G5 . C6 - . G5 C6 . E6 - - . D6 - C6 -",
                        "F5 . Bb5 - . F5 Bb5 . D6 - - . C6 - Bb5 -",
                        "C6 - Bb5 - A5 - G5 - E5 - - - . . . .",
                    },
                    Roots = new[] { 41, 36, 46, 36 }, Minor = new[] { false, false, false, false },
                    Bass = "R..F..O.R..F..O.", Drums = "K..S..K.K..S.hS.",
                };
            case Song.Snow:
                return new SongData
                {
                    Bpm = 116f, Lead = Wave.Bell,
                    Melody = new[]
                    {
                        "B5 - D6 - G6 - D6 - B5 - - - A5 - B5 -",
                        "G5 - B5 - E6 - B5 - G5 - - - . . . .",
                        "E5 - G5 - C6 - E6 - D6 - C6 - B5 - A5 -",
                        "F#5 - A5 - D6 - - - - - . . . . . . .",
                    },
                    Roots = new[] { 43, 40, 36, 38 }, Minor = new[] { false, true, false, false },
                    Bass = "R...O...F...O...", Drums = "K...h...S...h.h.", ArpAlways = true,
                };
            case Song.Volcano:
                return new SongData
                {
                    Bpm = 156f, Lead = Wave.Pulse12,
                    Melody = new[]
                    {
                        "E5 . E5 . G5 . E5 . B5 - A5 - G5 . F#5 .",
                        "E5 . E5 . G5 . E5 . C6 - B5 - A5 . G5 .",
                        "F#5 . F#5 . A5 . F#5 . D6 - C6 - B5 . A5 .",
                        "D#6 - - - B5 - - - F#5 - - - B5 . . .",
                    },
                    Roots = new[] { 40, 36, 38, 35 }, Minor = new[] { true, false, false, false },
                    Bass = "R.R.O.R.R.R.O.F.", Drums = "K.hSK.hSK.hSKKSS", ArpAlways = true,
                };
            case Song.Night: // noche: menor y misteriosa, con pulso constante para el último nivel
                return new SongData
                {
                    Bpm = 124f, Lead = Wave.Bell,
                    Melody = new[]
                    {
                        "A5 - . E5 A5 - C6 - B5 - . G5 E5 - - -",
                        "F5 - . C5 F5 - A5 - G5 - . E5 D5 - - -",
                        "A5 - C6 - E6 - D6 - C6 - B5 - C6 - A5 -",
                        "G#5 - - - E5 - - - B5 - - - . . . .",
                    },
                    Roots = new[] { 45, 41, 43, 40 }, Minor = new[] { true, false, false, false },
                    Bass = "R..O..R.F..O..R.", Drums = "K...h.S.K.h.S.hh", ArpAlways = true,
                };
            default: // jardín
                return new SongData
                {
                    Bpm = 140f, Lead = Wave.Pulse50,
                    Melody = new[]
                    {
                        "E5 - G5 - C6 - G5 - E5 - G5 - A5 - G5 -",
                        "A5 - C6 - E6 - C6 - A5 - . . G5 - E5 -",
                        "F5 - A5 - C6 - A5 - F5 - A5 - C6 - D6 -",
                        "D6 - B5 - G5 - B5 - D6 - - - . . . .",
                    },
                    Roots = new[] { 36, 45, 41, 43 }, Minor = new[] { false, true, false, false },
                    Bass = "R.O.R.O.R.O.F.O.", Drums = "K.h.S.h.K.K.S.h.",
                };
        }
    }

    private AudioClip GetSong(Song song)
    {
        if (!songClips.TryGetValue(song, out AudioClip clip))
        {
            clip = RenderSong(song.ToString(), DataFor(song));
            songClips[song] = clip;
        }
        return clip;
    }

    /// <summary>8 compases: la melodía dos veces; en la segunda vuelta se suma un arpegio.</summary>
    private static AudioClip RenderSong(string name, SongData data)
    {
        float stepSeconds = 60f / data.Bpm / 4f;
        int stepSamples = Mathf.RoundToInt(stepSeconds * SampleRate);
        const int bars = 8;
        float[] buffer = new float[stepSamples * 16 * bars];
        System.Random random = new System.Random(7);

        for (int pass = 0; pass < 2; pass++)
        {
            int passStep = pass * 64;

            // Melodía
            List<string> tokens = new List<string>();
            foreach (string bar in data.Melody)
                tokens.AddRange(bar.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] == "-" || tokens[i] == ".")
                    continue;
                int length = 1;
                while (i + length < tokens.Count && tokens[i + length] == "-")
                    length++;
                AddTone(buffer, (passStep + i) * stepSamples, length * stepSamples - stepSamples / 8,
                    Frequency(ParseNote(tokens[i])), data.Lead, 0.1f);
            }

            for (int bar = 0; bar < 4; bar++)
            {
                int barStep = passStep + bar * 16;
                int root = data.Roots[bar];

                // Bajo (triangular)
                for (int s = 0; s < 16; s++)
                {
                    char c = data.Bass[s];
                    if (c == '.')
                        continue;
                    int next = s + 1;
                    while (next < 16 && data.Bass[next] == '.')
                        next++;
                    int note = root + (c == 'O' ? 12 : c == 'F' ? 7 : 0);
                    int length = Mathf.Min(next - s, 4);
                    AddTriangle(buffer, (barStep + s) * stepSamples, length * stepSamples - stepSamples / 4,
                        Frequency(note), 0.11f);
                }

                // Arpegio suave del acorde
                if (pass == 1 || data.ArpAlways)
                {
                    int[] chord = { 0, data.Minor[bar] ? 3 : 4, 7, 12 };
                    for (int s = 0; s < 16; s++)
                        AddTone(buffer, (barStep + s) * stepSamples, stepSamples - stepSamples / 4,
                            Frequency(root + 24 + chord[s % 4]), Wave.Pulse12, pass == 1 ? 0.035f : 0.022f);
                }

                // Batería
                for (int s = 0; s < 16; s++)
                {
                    int start = (barStep + s) * stepSamples;
                    switch (data.Drums[s])
                    {
                        case 'K': AddKick(buffer, start); break;
                        case 'S': AddSnare(buffer, start, random); break;
                        case 'h': AddHat(buffer, start, random); break;
                    }
                }
            }
        }

        Normalize(buffer, 0.3f);
        AudioClip clip = AudioClip.Create("Music " + name, buffer.Length, 1, SampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    private static int ParseNote(string token)
    {
        int[] semitones = { 9, 11, 0, 2, 4, 5, 7 }; // A B C D E F G
        int semitone = semitones[token[0] - 'A'];
        int index = 1;
        if (token[index] == '#') { semitone++; index++; }
        else if (token[index] == 'b') { semitone--; index++; }
        int octave = int.Parse(token.Substring(index));
        return (octave + 1) * 12 + semitone;
    }

    private static float Frequency(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

    private static void AddTone(float[] buffer, int start, int length, float frequency, Wave wave, float amplitude)
    {
        float phase = 0f;
        float step = frequency / SampleRate;
        float duty = wave == Wave.Pulse12 ? 0.125f : wave == Wave.Pulse25 ? 0.25f : 0.5f;
        float seconds = length / (float)SampleRate;
        for (int i = 0; i < length && start + i < buffer.Length; i++)
        {
            float t = i / (float)SampleRate;
            float value;
            float envelope = Mathf.Min(1f, t / 0.004f) * Mathf.Clamp01((seconds - t) / 0.015f);
            if (wave == Wave.Bell)
            {
                float angle = 2f * Mathf.PI * phase;
                value = Mathf.Sin(angle) + 0.35f * Mathf.Sin(2f * angle) + 0.12f * Mathf.Sin(4f * angle);
                envelope *= Mathf.Exp(-t * 4.5f) * 1.3f;
            }
            else
            {
                value = phase < duty ? 1f : -1f;
                envelope *= 0.65f + 0.35f * Mathf.Exp(-t * 18f);
            }
            buffer[start + i] += value * amplitude * envelope;
            phase += step;
            if (phase >= 1f) phase -= 1f;
        }
    }

    private static void AddTriangle(float[] buffer, int start, int length, float frequency, float amplitude)
    {
        float phase = 0f;
        float step = frequency / SampleRate;
        float seconds = length / (float)SampleRate;
        for (int i = 0; i < length && start + i < buffer.Length; i++)
        {
            float t = i / (float)SampleRate;
            float value = Mathf.Round((4f * Mathf.Abs(phase - 0.5f) - 1f) * 8f) / 8f; // triángulo de 4 bits
            float envelope = Mathf.Min(1f, t / 0.003f) * Mathf.Clamp01((seconds - t) / 0.01f);
            buffer[start + i] += value * amplitude * envelope;
            phase += step;
            if (phase >= 1f) phase -= 1f;
        }
    }

    private static void AddKick(float[] buffer, int start)
    {
        int length = (int)(0.14f * SampleRate);
        float phase = 0f;
        for (int i = 0; i < length && start + i < buffer.Length; i++)
        {
            float t = i / (float)SampleRate;
            phase += (45f + 110f * Mathf.Exp(-t * 30f)) / SampleRate;
            buffer[start + i] += Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Exp(-t * 22f) * 0.2f;
        }
    }

    private static void AddSnare(float[] buffer, int start, System.Random random)
    {
        int length = (int)(0.13f * SampleRate);
        for (int i = 0; i < length && start + i < buffer.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            buffer[start + i] += (noise * 0.06f * Mathf.Exp(-t * 22f)
                                  + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.05f * Mathf.Exp(-t * 30f));
        }
    }

    private static void AddHat(float[] buffer, int start, System.Random random)
    {
        int length = (int)(0.04f * SampleRate);
        float previous = 0f;
        for (int i = 0; i < length && start + i < buffer.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            buffer[start + i] += (noise - previous) * 0.025f * Mathf.Exp(-t * 90f);
            previous = noise;
        }
    }

    private static void Normalize(float[] buffer, float peak)
    {
        float max = 0.0001f;
        foreach (float sample in buffer)
            max = Mathf.Max(max, Mathf.Abs(sample));
        float gain = peak / max;
        for (int i = 0; i < buffer.Length; i++)
            buffer[i] *= gain;
    }

    // ------------------------------------------------------------------ efectos

    private static AudioClip CreateSfxClip(Sfx sfx)
    {
        float[] buffer;
        switch (sfx)
        {
            case Sfx.Bounce: // "boing": barrido hacia arriba con vibrato
                buffer = Sweep(0.28f, 180f, 620f, Wave.Pulse50, 0.5f, 14f, 6f);
                break;
            case Sfx.Hit: // golpe seco: ruido corto y tono que cae
                buffer = Sweep(0.22f, 420f, 110f, Wave.Pulse25, 0.45f, 0f, 14f);
                AddNoiseBurst(buffer, 0, 0.08f, 0.5f, 0.25f, 40f);
                break;
            case Sfx.Explode: // explosión: ruido grave largo y tono que se hunde
                buffer = Sweep(0.9f, 160f, 38f, Wave.Pulse50, 0.35f, 0f, 4f);
                AddNoiseBurst(buffer, 0, 0.9f, 0.9f, 0.08f, 5f);
                break;
            case Sfx.Goal: // fanfarria: arpegio ascendente y nota final
                buffer = new float[(int)(1.0f * SampleRate)];
                int[] notes = { 72, 76, 79, 84 };
                int step = (int)(0.09f * SampleRate);
                for (int i = 0; i < notes.Length; i++)
                    AddTone(buffer, i * step, step - step / 6, Frequency(notes[i]), Wave.Pulse25, 0.5f);
                AddTone(buffer, 4 * step, buffer.Length - 4 * step - 200, Frequency(84), Wave.Pulse25, 0.5f);
                AddTone(buffer, 4 * step, buffer.Length - 4 * step - 200, Frequency(88), Wave.Pulse12, 0.25f);
                break;
            case Sfx.PanelOpen: // ventana: dos campanitas
                buffer = new float[(int)(0.5f * SampleRate)];
                AddTone(buffer, 0, (int)(0.3f * SampleRate), Frequency(79), Wave.Bell, 0.5f);
                AddTone(buffer, (int)(0.1f * SampleRate), (int)(0.4f * SampleRate), Frequency(84), Wave.Bell, 0.5f);
                break;
            case Sfx.PanelGo: // "¡a volar!": subida rápida
                buffer = Sweep(0.18f, 400f, 1300f, Wave.Pulse25, 0.4f, 0f, 8f);
                break;
            case Sfx.CircleClose: // cierre del círculo negro: bajada a saltos de semitono y golpe final
            {
                const float slide = 0.62f;
                buffer = new float[(int)(0.95f * SampleRate)];
                float phase = 0f;
                int slideSamples = (int)(slide * SampleRate);
                for (int i = 0; i < slideSamples; i++)
                {
                    float t = i / (float)SampleRate;
                    float midi = Mathf.Round(Mathf.Lerp(84f, 45f, t / slide)); // a saltos: suena a arcade
                    phase += Frequency((int)midi) / SampleRate;
                    if (phase >= 1f) phase -= 1f;
                    float envelope = Mathf.Min(1f, t / 0.005f) * Mathf.Lerp(1f, 0.5f, t / slide);
                    buffer[i] = (phase < 0.25f ? 1f : -1f) * 0.35f * envelope;
                }
                float thumpPhase = 0f;
                for (int i = slideSamples; i < buffer.Length; i++) // "clac" grave al cerrarse
                {
                    float t = (i - slideSamples) / (float)SampleRate;
                    thumpPhase += (40f + 90f * Mathf.Exp(-t * 25f)) / SampleRate;
                    buffer[i] += Mathf.Sin(2f * Mathf.PI * thumpPhase) * Mathf.Exp(-t * 14f) * 0.9f;
                }
                AddNoiseBurst(buffer, slideSamples, 0.12f, 0.6f, 0.15f, 35f);
                break;
            }
            case Sfx.CircleOpen: // apertura del círculo: subida a saltos de semitono y brillo final
            {
                const float slide = 0.5f;
                buffer = new float[(int)(0.8f * SampleRate)];
                float phase = 0f;
                int slideSamples = (int)(slide * SampleRate);
                for (int i = 0; i < slideSamples; i++)
                {
                    float t = i / (float)SampleRate;
                    float midi = Mathf.Round(Mathf.Lerp(48f, 84f, t / slide));
                    phase += Frequency((int)midi) / SampleRate;
                    if (phase >= 1f) phase -= 1f;
                    float envelope = Mathf.Min(1f, t / 0.005f) * Mathf.Lerp(0.6f, 1f, t / slide);
                    buffer[i] = (phase < 0.25f ? 1f : -1f) * 0.3f * envelope;
                }
                AddTone(buffer, slideSamples, buffer.Length - slideSamples - 100, Frequency(88), Wave.Bell, 0.45f);
                AddTone(buffer, slideSamples + 1600, buffer.Length - slideSamples - 1700, Frequency(91), Wave.Bell, 0.35f);
                break;
            }
            case Sfx.Hover:
                buffer = Sweep(0.05f, 660f, 880f, Wave.Pulse12, 0.25f, 0f, 30f);
                break;
            default: // Click
                buffer = Sweep(0.1f, 520f, 990f, Wave.Pulse25, 0.35f, 0f, 16f);
                break;
        }
        Normalize(buffer, 0.6f);
        AudioClip clip = AudioClip.Create("Sfx " + sfx, buffer.Length, 1, SampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    /// <summary>Tono que va de una frecuencia a otra, con vibrato opcional y caída exponencial.</summary>
    private static float[] Sweep(float seconds, float from, float to, Wave wave, float amplitude,
        float vibratoHz, float decay)
    {
        int length = (int)(seconds * SampleRate);
        float[] buffer = new float[length];
        float duty = wave == Wave.Pulse12 ? 0.125f : wave == Wave.Pulse25 ? 0.25f : 0.5f;
        float phase = 0f;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            float k = t / seconds;
            float frequency = Mathf.Lerp(from, to, k) * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * vibratoHz * t));
            phase += frequency / SampleRate;
            if (phase >= 1f) phase -= 1f;
            float envelope = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * decay) * Mathf.Clamp01((seconds - t) / 0.02f);
            buffer[i] = (phase < duty ? 1f : -1f) * amplitude * envelope;
        }
        return buffer;
    }

    /// <summary>Ruido filtrado (más grave cuanto menor es "smooth") que se apaga con "decay".</summary>
    private static void AddNoiseBurst(float[] buffer, int start, float seconds, float amplitude, float smooth, float decay)
    {
        System.Random random = new System.Random(11);
        int length = Mathf.Min((int)(seconds * SampleRate), buffer.Length - start);
        float low = 0f;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            low += ((float)(random.NextDouble() * 2.0 - 1.0) - low) * smooth;
            buffer[start + i] += low * amplitude * Mathf.Exp(-t * decay) * Mathf.Clamp01((seconds - t) / 0.02f);
        }
    }

    // ------------------------------------------------------------------ rotor

    /// <summary>
    /// Bucle de 1 s, muy suave: una máquina que hace poca fuerza (un ronroneo grave y redondo) y el roce
    /// apagado de una banda que se desliza. Sin agudos ni golpes. La cola se funde con el inicio.
    /// </summary>
    /// <summary>
    /// Bucle de 1 s: el "chop-chop" ligero de unas hélices. Soplos de aire apagados (ruido filtrado sin agudos)
    /// a 16 golpes por segundo con un toque grave muy suave. La cola se funde con el inicio.
    /// </summary>
    private static AudioClip CreateBladeClip()
    {
        int loop = SampleRate;
        int fade = SampleRate / 10;
        float[] raw = new float[loop + fade];
        System.Random random = new System.Random(11);
        float low1 = 0f, low2 = 0f;
        float cut = Mathf.Clamp01(2f * Mathf.PI * 700f / SampleRate);   // filtro a ~700 Hz
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low1 += (noise - low1) * cut;
            low2 += (low1 - low2) * cut;
            float pulse = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * 16f * t);
            pulse = pulse * pulse * pulse;
            float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * pulse;
            raw[i] = low2 * (0.15f + pulse) * 3f + thump * 0.2f;
        }

        float[] samples = new float[loop];
        for (int i = 0; i < loop; i++)
        {
            samples[i] = raw[i];
            if (i < fade)
            {
                float k = i / (float)fade;
                samples[i] = raw[i] * k + raw[loop + i] * (1f - k);
            }
        }
        Normalize(samples, 0.5f);
        AudioClip clip = AudioClip.Create("Helicopter Blades", loop, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateRotorClip()
    {
        int loop = SampleRate;
        int fade = SampleRate / 10;
        float[] raw = new float[loop + fade];
        System.Random random = new System.Random(3);
        float low1 = 0f, low2 = 0f, rumble = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low1 += (noise - low1) * 0.03f;          // roce apagado: sin siseo
            low2 += (low1 - low2) * 0.03f;
            rumble += (low2 - rumble) * 0.002f;      // sin retumbo
            float belt = (low2 - rumble) * 6f;
            float purr = Mathf.Sin(2f * Mathf.PI * 98f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 196f * t);
            float swell = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * t);
            raw[i] = (belt * 0.6f + purr * 0.25f) * swell;
        }

        float[] samples = new float[loop];
        for (int i = 0; i < loop; i++)
        {
            samples[i] = raw[i];
            if (i < fade)
            {
                float k = i / (float)fade;
                samples[i] = raw[i] * k + raw[loop + i] * (1f - k);
            }
        }
        Normalize(samples, 0.5f);
        AudioClip clip = AudioClip.Create("Helicopter Rotor", loop, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
