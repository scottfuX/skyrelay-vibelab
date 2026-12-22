using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // Procedural 3D spatial battlefield audio: taiko/war drums, brass horn rallies,
    // capture fanfare, wall/mid-air clash taps, and double-beat critical danger drums.
    sealed class SkyrelayAudio
    {
        const int SampleRate = 44100;
        const int SpatialPoolSize = 6;

        const string MusicKey = "Skyrelay.Music.v1";
        readonly AudioSource music, wind, rain;
        bool focused = true, suspended;
        float duck;
        double pauseAfter;
        public bool MusicEnabled { get; private set; }
        readonly AudioSource uiSource;
        readonly AudioSource[] spatialPool = new AudioSource[SpatialPoolSize];
        readonly List<AudioClip> clips = new List<AudioClip>(12);
        int poolCursor;
        float lastClashTime = -10f;
        float lastAlarmTime = -10f;

        readonly AudioClip rallyDrumClip;
        readonly AudioClip dispatchDrumClip;
        readonly AudioClip rallyHornClip;
        readonly AudioClip captureWinClip;
        readonly AudioClip captureEnemyClip;
        readonly AudioClip clashClip;
        readonly AudioClip aidClip;
        readonly AudioClip dangerAlarmClip;
        readonly AudioClip buttonClip;
        readonly AudioClip winClip;
        readonly AudioClip loseClip;
        readonly AudioClip cardPickClip;
        readonly AudioClip skyfireClip;
        readonly AudioClip frostClip;
        readonly AudioClip thunderClip;
        readonly AudioClip conscriptClip;
        readonly AudioClip marchClip;
        readonly AudioClip ironWallClip;
        readonly AudioClip enemyCardClip;

        static readonly float[] RallyScale = { 1.00f, 1.122f, 1.260f, 1.335f, 1.498f, 1.682f, 1.888f };

        public SkyrelayAudio(GameObject host)
        {
            MusicEnabled = PlayerPrefs.GetInt(MusicKey, 1) != 0;
            music = new GameObject("Floating Harbor").AddComponent<AudioSource>();
            music.transform.SetParent(host.transform,false);
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0;
            music.priority = 96;
            music.volume = 0;
            music.clip = Resources.Load<AudioClip>("FloatingHarbor");
            if (!music.clip) Debug.LogError("Missing FloatingHarbor music");
            AudioSource Bed(AudioClip clip)
            {
                var source=host.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.loop=true;
                source.volume=0;
                source.priority=180;
                source.clip=Register(clip);
                return source;
            }
            float low=0, mid=0;
            wind=Bed(MakeClip("Offshore wind",4,(i,t) =>
            {
                low+=.043f*(PseudoNoise(i)-low);
                return low*(.85f-.15f*Mathf.Cos(t*1.5707963f));
            }));
            rain=Bed(MakeClip("Rain veil",3,(i,t) =>
            {
                mid+=.45f*(PseudoNoise(i+9000)-mid);
                return mid;
            }));
            uiSource = host.AddComponent<AudioSource>();
            uiSource.spatialBlend = 0f;
            uiSource.playOnAwake = false;
            uiSource.volume = 0.36f;

            for (int i = 0; i < SpatialPoolSize; i++)
            {
                var node = new GameObject("BattleAudio3D_" + i);
                node.transform.SetParent(host.transform, false);
                var src = node.AddComponent<AudioSource>();
                src.spatialBlend = 0.80f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 0.35f;
                src.maxDistance = 4.2f;
                src.dopplerLevel = 0f;
                src.playOnAwake = false;
                src.volume = 0.42f;
                spatialPool[i] = src;
            }

            rallyDrumClip = Register(BuildRallyDrum());
            dispatchDrumClip = Register(BuildDispatchDrum());
            rallyHornClip = Register(BuildRallyHorn());
            captureWinClip = Register(BuildCaptureWin());
            captureEnemyClip = Register(BuildCaptureEnemy());
            clashClip = Register(BuildClashTap());
            aidClip = Register(BuildAidChime());
            dangerAlarmClip = Register(BuildDangerAlarm());
            buttonClip = Register(BuildButtonClick());
            winClip = Register(BuildVictoryFanfare());
            loseClip = Register(BuildDefeatCadence());
            cardPickClip = Register(BuildCardPick());
            skyfireClip = Register(BuildSkyfire());
            frostClip = Register(BuildFrostSeal());
            thunderClip = Register(BuildThunderstorm());
            conscriptClip = Register(BuildConscript());
            marchClip = Register(BuildForcedMarch());
            ironWallClip = Register(BuildIronWall());
            enemyCardClip = Register(BuildEnemyCardReveal());
        }

        public void ToggleMusic()
        {
            MusicEnabled = !MusicEnabled;
            PlayerPrefs.SetInt(MusicKey, MusicEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void Focus(bool value)
        {
            focused = value;
            if (!focused) Silence();
        }

        public void Suspend(bool value)
        {
            suspended = value;
            if (suspended) Silence();
        }

        void Silence()
        {
            // Let the mixer ramp to zero before freezing the transport. During OS
            // suspension the DSP clock itself stops, so a late callback stays muted.
            wind.volume = rain.volume = music.volume = 0;
            pauseAfter = AudioSettings.dspTime + .04;
        }

        // One transport survives missions and restarts. Only this source follows the music switch.
        public void Mix(float dt, bool paused, float night, float rainfall)
        {
            if (!Application.isPlaying || !music.clip) return;
            if (!focused || suspended)
            {
                if (music.isPlaying && AudioSettings.dspTime >= pauseAfter) music.Pause();
                return;
            }
            void Weather(AudioSource source,float level)
            {
                if(paused || duck>0) level*=.38f;
                source.volume=Mathf.MoveTowards(source.volume,level,dt*.023f);
                if(source.volume>0 && !source.isPlaying) source.Play();
                if(source.volume==0 && source.isPlaying) source.Stop();
            }
            Weather(wind,.013f+.011f*rainfall);
            Weather(rain,.014f*rainfall);
            float target = paused || !MusicEnabled ? 0 : Mathf.Lerp(.077f,.055f,night);
            if (duck>0)
            {
                target *= .58f;
                duck -= dt;
            }
            if (target > 0 && !music.isPlaying)
            {
                music.UnPause();
                if (!music.isPlaying) music.Play();
            }
            music.volume = Mathf.MoveTowards(music.volume,target,Mathf.Min(dt,.1f)*(target==0 ? .18f : target<music.volume ? .37f : .064f));
            if (music.volume==0 && target==0 && music.isPlaying) music.Pause();
        }

        AudioClip Register(AudioClip clip)
        {
            clips.Add(clip);
            return clip;
        }

        void PlaySpatial(AudioClip clip, Vector3 worldPos, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            var src = spatialPool[poolCursor];
            poolCursor = (poolCursor + 1) % SpatialPoolSize;
            src.transform.position = worldPos;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        public void PlayRallyDrum(int rallyCount, Vector3 worldPos)
        {
            duck = .29f;
            int idx = Mathf.Clamp(rallyCount - 1, 0, RallyScale.Length - 1);
            PlaySpatial(rallyDrumClip, worldPos, 0.88f, RallyScale[idx]);
        }

        public void PlayDispatch(int routeCount, Vector3 worldPos)
        {
            duck = .4f;
            if (routeCount >= 2)
                PlaySpatial(rallyHornClip, worldPos, 0.96f, 1f);
            else
                PlaySpatial(dispatchDrumClip, worldPos, 0.86f, 1f);
        }

        public void PlayCapture(bool playerCaptured, Vector3 worldPos)
        {
            PlaySpatial(playerCaptured ? captureWinClip : captureEnemyClip, worldPos, playerCaptured ? 0.95f : 0.78f, 1f);
        }

        public void PlayImpact(Vector3 worldPos, bool aid, float now)
        {
            if (aid)
            {
                PlaySpatial(aidClip, worldPos, 0.52f, 1f);
                return;
            }
            if (now - lastClashTime < 0.14f) return;
            lastClashTime = now;
            PlaySpatial(clashClip, worldPos, 0.58f, 0.94f + (poolCursor % 3) * 0.06f);
        }

        public void PlayDangerAlarm(Vector3 worldPos, float now)
        {
            if (now - lastAlarmTime < 2.2f) return;
            lastAlarmTime = now;
            PlaySpatial(dangerAlarmClip, worldPos, 0.85f, 1f);
        }

        public void PlayButton() => uiSource?.PlayOneShot(buttonClip, 0.85f);
        public void PlayWin() => uiSource?.PlayOneShot(winClip, 0.95f);
        public void PlayLose() => uiSource?.PlayOneShot(loseClip, 0.90f);

        public void PlayCardPick(bool cancelReturn = false)
        {
            if (uiSource == null || cardPickClip == null) return;
            uiSource.pitch = cancelReturn ? 0.84f : 1.08f;
            uiSource.PlayOneShot(cardPickClip, cancelReturn ? 0.55f : 0.82f);
            uiSource.pitch = 1f;
        }

        public void PlayCardCast(CardKind card, Vector3 worldPos)
        {
            duck = .4f;
            AudioClip clip = card switch
            {
                CardKind.Skyfire => skyfireClip,
                CardKind.FrostSeal => frostClip,
                CardKind.Thunderstorm => thunderClip,
                CardKind.Conscript => conscriptClip,
                CardKind.ForcedMarch => marchClip,
                _ => ironWallClip
            };
            PlaySpatial(clip, worldPos, 0.96f, 1f);
        }

        public void PlayEnemyCardReveal(Vector3 worldPos)
        {
            PlaySpatial(enemyCardClip, worldPos, 0.92f, 1f);
        }

        static float PseudoNoise(int i)
        {
            uint x = (uint)(i * 374761393 + 668265263);
            x = (x ^ (x >> 13)) * 1274126177u;
            return ((x ^ (x >> 16)) & 0xffffu) / 32768f - 1f;
        }

        static AudioClip MakeClip(string name, float seconds, System.Func<int, float, float> generator)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
                samples[i] = Mathf.Clamp(generator(i, i / (float)SampleRate), -0.95f, 0.95f);
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static AudioClip BuildRallyDrum()
        {
            return MakeClip("RallyDrum", 0.14f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 240f) * Mathf.Exp(-t * 24f);
                float body = Mathf.Sin(2f * Mathf.PI * (185f * t - 320f * t * t * 0.5f));
                float rim = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 46f) * 0.38f;
                float click = PseudoNoise(i) * Mathf.Exp(-t * 140f) * 0.22f;
                return (body * 0.65f + rim + click) * env * 0.55f;
            });
        }

        static AudioClip BuildDispatchDrum()
        {
            return MakeClip("DispatchDrum", 0.22f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 180f) * Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(125f, 64f, Mathf.Min(1f, t * 9f));
                float drum = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f;
                float brass = (Mathf.Sin(2f * Mathf.PI * 293.66f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 440f * t)) *
                              Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 16f) * 0.26f;
                float skin = PseudoNoise(i) * Mathf.Exp(-t * 95f) * 0.20f;
                return (drum + brass + skin) * env * 0.58f;
            });
        }

        static AudioClip BuildRallyHorn()
        {
            return MakeClip("RallyHorn", 0.42f, (i, t) =>
            {
                // Double war-drum pulse + heroic rising fifth horn (D4 -> A4).
                float d1 = Mathf.Exp(-t * 20f) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 62f, Mathf.Min(1f, t * 11f)) * t);
                float t2 = Mathf.Max(0f, t - 0.11f);
                float d2 = t >= 0.11f ? Mathf.Exp(-t2 * 16f) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(136f, 68f, Mathf.Min(1f, t2 * 10f)) * t2) : 0f;
                float hornFreq = t < 0.14f ? 293.66f : 440.00f;
                float hornEnv = Mathf.Min(1f, t * 22f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.42f), 1.35f);
                float horn = (Mathf.Sin(2f * Mathf.PI * hornFreq * t) +
                              0.42f * Mathf.Sin(2f * Mathf.PI * hornFreq * 2f * t) +
                              0.18f * Mathf.Sin(2f * Mathf.PI * hornFreq * 3f * t)) * hornEnv * 0.32f;
                return ((d1 + d2) * 0.52f + horn) * 0.56f;
            });
        }

        static AudioClip BuildCaptureWin()
        {
            return MakeClip("CaptureWin", 0.52f, (i, t) =>
            {
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(112f, 54f, Mathf.Min(1f, t * 8f)) * t) * Mathf.Exp(-t * 11f) * 0.52f;
                float chordEnv = Mathf.Min(1f, t * 30f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.52f), 1.5f);
                // Bright C5 - E5 - G5 triad with gentle stagger.
                float c5 = Mathf.Sin(2f * Mathf.PI * 523.25f * t);
                float e5 = t > 0.04f ? Mathf.Sin(2f * Mathf.PI * 659.25f * (t - 0.04f)) : 0f;
                float g5 = t > 0.08f ? Mathf.Sin(2f * Mathf.PI * 783.99f * (t - 0.08f)) : 0f;
                float chime = (c5 * 0.40f + e5 * 0.34f + g5 * 0.34f) * chordEnv * 0.44f;
                return (boom + chime) * 0.60f;
            });
        }

        static AudioClip BuildCaptureEnemy()
        {
            return MakeClip("CaptureEnemy", 0.38f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 35f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.38f), 1.4f);
                float f = t < 0.15f ? 196f : 155.56f;
                float low = Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t);
                return low * env * 0.36f;
            });
        }

        static AudioClip BuildClashTap()
        {
            return MakeClip("ClashTap", 0.09f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 320f) * Mathf.Exp(-t * 44f);
                float steel = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.22f;
                float hit = PseudoNoise(i) * Mathf.Exp(-t * 85f) * 0.45f;
                return (steel + hit) * env * 0.45f;
            });
        }

        static AudioClip BuildAidChime()
        {
            return MakeClip("AidChime", 0.18f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 90f) * Mathf.Exp(-t * 18f);
                float f = t < 0.06f ? 587.33f : 880f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.34f;
            });
        }

        static AudioClip BuildDangerAlarm()
        {
            // Deep ominous double-beat alarm war-drum.
            return MakeClip("DangerAlarm", 0.44f, (i, t) =>
            {
                float b1 = Mathf.Exp(-t * 18f) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(118f, 78f, Mathf.Min(1f, t * 10f)) * t);
                float t2 = Mathf.Max(0f, t - 0.17f);
                float b2 = t >= 0.17f ? Mathf.Exp(-t2 * 16f) * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(128f, 82f, Mathf.Min(1f, t2 * 10f)) * t2) : 0f;
                float pulse = (t < 0.16f ? Mathf.Exp(-t * 15f) : Mathf.Exp(-t2 * 13f));
                float horn = (Mathf.Sin(2f * Mathf.PI * 220f * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * 233.08f * t)) * pulse * 0.16f;
                return ((b1 + b2) * 0.65f + horn) * 0.56f;
            });
        }

        static AudioClip BuildButtonClick()
        {
            return MakeClip("ButtonClick", 0.075f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 180f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.075f), 1.8f);
                float w = Mathf.Sin(2f * Mathf.PI * 620f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 930f * t);
                return w * env * 0.36f;
            });
        }

        static AudioClip BuildVictoryFanfare()
        {
            return MakeClip("VictoryFanfare", 0.62f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 28f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.62f), 1.35f);
                float f = t < 0.14f ? 523.25f : t < 0.28f ? 659.25f : 783.99f;
                float main = Mathf.Sin(2f * Mathf.PI * f * t) + 0.32f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t);
                float bass = Mathf.Sin(2f * Mathf.PI * 261.63f * t) * 0.30f;
                return (main * 0.55f + bass) * env * 0.46f;
            });
        }

        static AudioClip BuildDefeatCadence()
        {
            return MakeClip("DefeatCadence", 0.48f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 24f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.48f), 1.4f);
                float f = t < 0.20f ? 220f : 164.81f;
                float w = Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t);
                return w * env * 0.44f;
            });
        }

        static AudioClip BuildCardPick()
        {
            return MakeClip("CardPick", 0.08f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 260f) * Mathf.Exp(-t * 42f);
                float snap = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 880f, t * 12f) * t) * 0.48f;
                float rustle = PseudoNoise(i) * Mathf.Exp(-t * 75f) * 0.28f;
                return (snap + rustle) * env * 0.55f;
            });
        }

        static AudioClip BuildSkyfire()
        {
            return MakeClip("CardSkyfire", 0.68f, (i, t) =>
            {
                float whistle = t < 0.24f
                    ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(980f, 220f, t / 0.24f) * t) * Mathf.Min(1f, t * 25f) * (1f - t / 0.24f) * 0.34f
                    : 0f;
                float bt = Mathf.Max(0f, t - 0.16f);
                float boom = t >= 0.16f
                    ? (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(118f, 42f, Mathf.Min(1f, bt * 4f)) * bt) * 0.62f +
                       PseudoNoise(i) * 0.44f) * Mathf.Exp(-bt * 6.5f)
                    : 0f;
                return (whistle + boom) * 0.62f;
            });
        }

        static AudioClip BuildFrostSeal()
        {
            return MakeClip("CardFrostSeal", 0.52f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 140f) * Mathf.Exp(-t * 7.5f);
                float chime = Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.32f +
                              Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.28f +
                              Mathf.Sin(2f * Mathf.PI * 2637f * t) * Mathf.Exp(-t * 14f) * 0.24f;
                float crack = PseudoNoise(i) * Mathf.Exp(-t * 50f) * 0.24f;
                return (chime + crack) * env * 0.52f;
            });
        }

        static AudioClip BuildThunderstorm()
        {
            return MakeClip("CardThunderstorm", 0.65f, (i, t) =>
            {
                float crack = PseudoNoise(i) * Mathf.Exp(-t * 28f) * 0.55f;
                float rumble = (Mathf.Sin(2f * Mathf.PI * 68f * t) * 0.45f + PseudoNoise(i / 4) * 0.42f) *
                               Mathf.Min(1f, t * 18f) * Mathf.Exp(-t * 4.8f);
                return (crack + rumble) * 0.58f;
            });
        }

        static AudioClip BuildConscript()
        {
            return MakeClip("CardConscript", 0.46f, (i, t) =>
            {
                float f = t < 0.12f ? 392f : t < 0.24f ? 523.25f : 659.25f;
                float env = Mathf.Min(1f, t * 35f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.46f), 1.3f);
                float horn = Mathf.Sin(2f * Mathf.PI * f * t) + 0.36f * Mathf.Sin(2f * Mathf.PI * f * 2f * t);
                return horn * env * 0.40f;
            });
        }

        static AudioClip BuildForcedMarch()
        {
            return MakeClip("CardForcedMarch", 0.42f, (i, t) =>
            {
                float f = t < 0.14f ? 440f : 587.33f;
                float env = Mathf.Min(1f, t * 45f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.42f), 1.25f);
                float wind = PseudoNoise(i) * Mathf.Exp(-t * 9f) * 0.16f;
                float brass = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.38f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t)) * 0.40f;
                return (brass + wind) * env;
            });
        }

        static AudioClip BuildIronWall()
        {
            return MakeClip("CardIronWall", 0.48f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 220f) * Mathf.Exp(-t * 7.5f);
                float clang = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.44f +
                              Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.28f +
                              Mathf.Sin(2f * Mathf.PI * 987.7f * t) * Mathf.Exp(-t * 16f) * 0.22f;
                return clang * env * 0.56f;
            });
        }

        static AudioClip BuildEnemyCardReveal()
        {
            return MakeClip("EnemyCardReveal", 0.54f, (i, t) =>
            {
                float env = Mathf.Min(1f, t * 26f) * Mathf.Pow(Mathf.Clamp01(1f - t / 0.54f), 1.3f);
                float f = t < 0.22f ? 146.83f : 138.59f; // Menacing D3 -> C#3 brass/drum sting
                float brass = Mathf.Sin(2f * Mathf.PI * f * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * f * 2f * t) +
                              0.22f * Mathf.Sin(2f * Mathf.PI * f * 3f * t);
                float drum = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(105f, 52f, Mathf.Min(1f, t * 8f)) * t) * Mathf.Exp(-t * 12f) * 0.5f;
                return (brass * 0.34f + drum) * env * 0.62f;
            });
        }

        public void Dispose()
        {
            if (music) music.Stop();
            if (rain) rain.Stop();
            if (wind) wind.Stop();
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i] == null) continue;
                if (Application.isPlaying) Object.Destroy(clips[i]);
                else Object.DestroyImmediate(clips[i]);
            }
            clips.Clear();
        }
    }
}
