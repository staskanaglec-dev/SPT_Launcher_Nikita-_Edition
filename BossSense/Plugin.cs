using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace BossSense;

// BossSense — звуковой "эхолот" по боссу из белого списка ролей (см. TargetRoles
// ниже), без точных координат на экране. Работает ЦИКЛАМИ, а не непрерывным лупом
// (так попросил Стасян — старая версия с постоянным нарастающим лупом "очень напрягала"):
//   1. Цель попадает в радиус TriggerDistance (100м) — один раз полностью
//      проигрывается райзер (не зацикленный one-shot, не обрывается и не повторяется).
//   2. Когда дистанция до цели опускается до HeartbeatStartDistance (40м),
//      включается heartbeat-луп, громкость которого плавно растёт по мере
//      приближения к HeartbeatEndDistance (5м).
//   3. На дистанции <= HeartbeatEndDistance (5м) — звук полностью выключается.
//   4. Новый цикл (снова шаги 1-3) может запуститься только через CooldownSeconds
//      (5 минут) после срабатывания предыдущего — не раньше, даже если игрок
//      уже за это время несколько раз заходил и выходил из радиуса.
// Никакого Harmony-патча — просто вотчер (MonoBehaviour), который раз в ~0.2с
// смотрит дистанцию до ближайшей цели среди живых игроков в рейде. Такой же
// подход к "не патчить игру, а наблюдать", как в NicknameIcon (см. NicknameWatcher там).
[BepInPlugin("com.stas.bosssense", "BD-Scourge sound detected", "1.0.0")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    internal static ConfigEntry<bool> ModEnabled;
    internal static ConfigEntry<float> TriggerDistance;        // было FarDistance — дистанция запуска разового райзера
    internal static ConfigEntry<float> HeartbeatStartDistance; // с какой дистанции начинает расти heartbeat
    internal static ConfigEntry<float> HeartbeatEndDistance;   // было NearDistance — дистанция, на которой всё выключается
    internal static ConfigEntry<float> CooldownSeconds;        // минимальный интервал между циклами

    // v1.1.0 — Стасян попросил отдельные вкл/выкл и громкость для КАЖДОГО звука (настройки
    // теперь выставляются прямо из лаунчера, см. SPT.Launcher/src/UI/BossSenseSettingsPage.cs):
    // "Обнаружение" = разовый звук-райзер (detect.wav) на TriggerDistance,
    // "Контакт" = нарастающий heartbeat-луп (heartbeat_loop.wav) от HeartbeatStartDistance до HeartbeatEndDistance.
    // Раньше был один общий VolumeMultiplier на оба слоя — убрали в пользу раздельных.
    internal static ConfigEntry<bool> DetectionEnabled;
    internal static ConfigEntry<float> DetectionVolume;
    internal static ConfigEntry<bool> ContactEnabled;
    internal static ConfigEntry<float> ContactVolume;

    // Стасян попросил реагировать НЕ на всех боссов, а только на эти две группы.
    // Точные внутриигровые ID роли (WildSpawnType), найденные в самих файлах
    // базы локаций (database/locations/*/base.json, поле BossLocationSpawn):
    //   - Scourge (ивент-зона на Лабораторке): "bossScourgeEventLab" + его свита "followerScourgeEventLab"
    //   - Black Division (ивент-зона на Терминале): весь отряд числится под одной ролью "blackDivision"
    // Сравниваем по строке через ToString() — не завязываемся на конкретный
    // enum-тип WildSpawnType, устойчивее к различиям версий интероп-сборок.
    internal static readonly HashSet<string> TargetRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "bossScourgeEventLab",
        "followerScourgeEventLab",
        "blackDivision",      // на случай, если где-то встречается и так
        "pmcBotBlackDiv",     // реальная игровая роль Black Division (подтверждено логами: BossName в JSON базы ("blackDivision") отличается от фактического Role/WildSpawnType бота в рейде)
        "bossWedgeLab",       // Black Division в этой BE-версии игры технически называется "Wedge" — подтверждено логами с ником "Inferno"/"Wedge" и нашивкой "BLACK DIVISION" на броне
        "followerWedgeLab",   // свита Wedge/Black Division
    };

    public override void Load()
    {
        Logger = Log;

        ModEnabled = Config.Bind("General", "Enabled", true,
            "Включить/выключить мод полностью");
        TriggerDistance = Config.Bind("General", "FarDistanceMeters", 100f,
            "Дистанция, на которой один раз полностью проигрывается райзер (не лупится)");
        HeartbeatStartDistance = Config.Bind("General", "HeartbeatStartDistanceMeters", 40f,
            "Дистанция, с которой начинает расти громкость heartbeat");
        HeartbeatEndDistance = Config.Bind("General", "NearDistanceMeters", 5f,
            "Дистанция, на которой звук полностью выключается");
        CooldownSeconds = Config.Bind("General", "CooldownSeconds", 300f,
            "Минимальный интервал между циклами (повторный райзер раньше не сработает)");

        DetectionEnabled = Config.Bind("General", "DetectionEnabled", true,
            "Включить/выключить звук 'Обнаружение' (разовый звук на TriggerDistance)");
        DetectionVolume = Config.Bind("General", "DetectionVolume", 0.35f,
            "Громкость звука 'Обнаружение' (0..1)");
        ContactEnabled = Config.Bind("General", "ContactEnabled", true,
            "Включить/выключить звук 'Контакт' (нарастающий heartbeat между HeartbeatStartDistance и HeartbeatEndDistance)");
        ContactVolume = Config.Bind("General", "ContactVolume", 1f,
            "Громкость звука 'Контакт' (0..1)");

        StartWatcher();

        Logger.LogInfo("BossSense: Load() done.");
    }

    private static void StartWatcher()
    {
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<BossSenseWatcher>();
            var go = new GameObject("BossSenseWatcher");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<BossSenseWatcher>();
            Logger.LogInfo("BossSense: вотчер запущен");
        }
        catch (Exception e)
        {
            Logger.LogWarning($"BossSense: не удалось запустить вотчер: {e.Message}");
        }
    }

    // Грузит .wav, зашитый в саму .dll как embedded resource, в Unity AudioClip.
    // Простой самодельный WAV-парсер — поддерживает ровно то, что мы сами
    // сгенерировали (16-bit PCM, mono), без претензии на универсальность.
    internal static AudioClip LoadWavClip(string resourceFileName)
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            var resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(resourceFileName, StringComparison.OrdinalIgnoreCase));
            if (resName == null)
            {
                Logger.LogWarning($"BossSense: embedded-ресурс не найден: {resourceFileName}");
                return null;
            }

            byte[] bytes;
            using (var stream = asm.GetManifestResourceStream(resName))
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                bytes = ms.ToArray();
            }

            int channels = 1;
            int sampleRate = 44100;
            int bitsPerSample = 16;
            int dataOffset = -1;
            int dataLength = 0;

            int pos = 12; // после "RIFF" + size(4) + "WAVE"
            while (pos + 8 <= bytes.Length)
            {
                string chunkId = Encoding.ASCII.GetString(bytes, pos, 4);
                int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                int chunkDataStart = pos + 8;

                if (chunkId == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, chunkDataStart + 2);
                    sampleRate = BitConverter.ToInt32(bytes, chunkDataStart + 4);
                    bitsPerSample = BitConverter.ToInt16(bytes, chunkDataStart + 14);
                }
                else if (chunkId == "data")
                {
                    dataOffset = chunkDataStart;
                    dataLength = chunkSize;
                    break;
                }

                pos = chunkDataStart + chunkSize + (chunkSize % 2); // чанки выровнены по 2 байта
            }

            if (dataOffset < 0 || bitsPerSample != 16)
            {
                Logger.LogWarning($"BossSense: не смог разобрать WAV {resourceFileName} (bits={bitsPerSample})");
                return null;
            }

            int sampleCount = dataLength / 2 / channels;
            var samples = new float[sampleCount * channels];
            for (int i = 0; i < samples.Length; i++)
            {
                short s = BitConverter.ToInt16(bytes, dataOffset + i * 2);
                samples[i] = s / 32768f;
            }

            var clip = AudioClip.Create(resourceFileName, sampleCount, channels, sampleRate, false);
            clip.SetData(samples, 0);
            // ВАЖНО: без этого при загрузке рейда (смена сцены) Unity считает наш
            // рантайм-клип "неиспользуемым" и выгружает его данные через
            // Resources.UnloadUnusedAssets() — клип остаётся не-null, но становится
            // пустым (samples=0), и звук молча перестаёт играть. Подтверждено логами:
            // сразу после загрузки клип был валиден (длина 4с/2.1с), а в рейде —
            // clip.samples == 0 у того же объекта.
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }
        catch (Exception e)
        {
            Logger.LogError($"BossSense: ошибка загрузки {resourceFileName}: {e}");
            return null;
        }
    }
}

// Раз в ~0.2с смотрит дистанцию до ближайшего бота из Plugin.TargetRoles
// среди живых игроков рейда и крутит громкость/питч двух звуковых слоёв:
//   - _riserSource — one-shot, проигрывается ровно один раз при входе цели в TriggerDistance
//   - _heartbeatSource — луп, зона HeartbeatStartDistance..HeartbeatEndDistance, громкость растёт по мере приближения
// Если цели нет в рейде (не тот ивент, уже умер, рейд закончился) — heartbeat
// сразу затухает; райзер как one-shot сам доигрывает до конца и не обрывается.
public class BossSenseWatcher : MonoBehaviour
{
    public BossSenseWatcher(IntPtr ptr) : base(ptr)
    {
    }

    private AudioSource _riserSource;
    private AudioSource _heartbeatSource;
    private float _scanTimer;
    private bool _loggedTickError;
    private float _debugTimer; // временная диагностика — убрать после отладки
    private bool _loggedRoleFetchError;

    // Состояние цикла: один раз сработавший райзер блокирует новые срабатывания
    // на CooldownSeconds. _cooldownTimer считает время с момента последнего триггера.
    private bool _riserFiredThisCycle;
    private float _cooldownTimer = 999999f; // огромное значение — чтобы самый первый цикл не ждал кулдаун

    private void Awake()
    {
        try
        {
            var riserClip = Plugin.LoadWavClip("detect.wav");
            var heartbeatClip = Plugin.LoadWavClip("heartbeat_loop.wav");

            _riserSource = gameObject.AddComponent<AudioSource>();
            _riserSource.clip = riserClip;
            _riserSource.loop = false; // one-shot — не лупится, проигрывается один раз полностью
            _riserSource.playOnAwake = false;
            _riserSource.spatialBlend = 0f; // чисто 2D/эмбиент — без направления на источник
            _riserSource.volume = 1f; // базовая громкость для PlayOneShot(clip, volumeScale) — масштабируем через volumeScale, не через .volume
            _riserSource.enabled = true;
            _riserSource.bypassEffects = true;
            _riserSource.bypassListenerEffects = true;
            _riserSource.bypassReverbZones = true;
            _riserSource.ignoreListenerVolume = true; // не зависеть от игровых слайдеров громкости
            _riserSource.ignoreListenerPause = true;

            _heartbeatSource = gameObject.AddComponent<AudioSource>();
            _heartbeatSource.clip = heartbeatClip;
            _heartbeatSource.loop = true;
            _heartbeatSource.playOnAwake = false;
            _heartbeatSource.spatialBlend = 0f;
            _heartbeatSource.volume = 0f;
            _heartbeatSource.enabled = true;
            _heartbeatSource.bypassEffects = true;
            _heartbeatSource.bypassListenerEffects = true;
            _heartbeatSource.bypassReverbZones = true;
            _heartbeatSource.ignoreListenerVolume = true;
            _heartbeatSource.ignoreListenerPause = true;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"BossSense: ошибка инициализации AudioSource: {e}");
        }
    }

    private void Update()
    {
        if (_riserSource == null || _heartbeatSource == null)
        {
            return; // Awake не смог создать источники — дальше делать нечего
        }

        if (!Plugin.ModEnabled.Value)
        {
            StopAll();
            return;
        }

        _scanTimer += Time.deltaTime;
        if (_scanTimer < 0.2f)
        {
            return;
        }
        _scanTimer = 0f;

        try
        {
            Tick();
        }
        catch (Exception e)
        {
            if (!_loggedTickError)
            {
                _loggedTickError = true; // не спамим лог каждые 0.2с, если что-то сломано
                Plugin.Logger.LogError($"BossSense: ошибка в Tick(): {e}");
            }
            StopAll();
        }
    }

    private void EnsureClipAlive(AudioSource source, string resourceFileName)
    {
        // Подстраховка: если клип вдруг снова опустеет (samples==0) — например, после
        // ещё одной смены сцены — пересоздаём его на лету, а не остаёмся немыми навсегда.
        if (source != null && (source.clip == null || source.clip.samples == 0))
        {
            var wasPlaying = source.isPlaying;
            var vol = source.volume;
            var newClip = Plugin.LoadWavClip(resourceFileName);
            source.clip = newClip;
            source.volume = vol;
            if (newClip != null)
            {
                Plugin.Logger.LogWarning($"BossSense: клип {resourceFileName} был пуст (выгружен) — пересоздал на лету");
                if (wasPlaying)
                {
                    source.Play();
                }
            }
        }
    }

    private void Tick()
    {
        _debugTimer += 0.2f;
        bool logThisTick = _debugTimer > 5f; // временная диагностика раз в ~5с
        if (logThisTick) _debugTimer = 0f;

        EnsureClipAlive(_riserSource, "detect.wav");
        EnsureClipAlive(_heartbeatSource, "heartbeat_loop.wav");

        var gameWorld = Singleton<GameWorld>.Instance;
        if (gameWorld == null)
        {
            if (logThisTick) Plugin.Logger.LogInfo("BossSense DEBUG: GameWorld.Instance == null (не в рейде?)");
            StopAll(); // не в рейде (меню/хидаут между рейдами) — тишина
            return;
        }

        var players = gameWorld.AllAlivePlayersList;
        if (players == null)
        {
            if (logThisTick) Plugin.Logger.LogInfo("BossSense DEBUG: AllAlivePlayersList == null");
            StopAll();
            return;
        }

        if (logThisTick) Plugin.Logger.LogInfo($"BossSense DEBUG: в AllAlivePlayersList {CountSafe(players)} игроков");

        Vector3? myPos = null;
        foreach (var p in players)
        {
            if (p != null && p.IsYourPlayer)
            {
                myPos = p.gameObject.transform.position;
                break;
            }
        }

        if (myPos == null)
        {
            if (logThisTick) Plugin.Logger.LogInfo("BossSense DEBUG: не нашёл IsYourPlayer среди AllAlivePlayersList");
            StopAll();
            return;
        }

        bool foundTarget = false;
        float nearestDist = float.MaxValue;
        string nearestRole = null;
        int rolesSeen = 0;

        foreach (var p in players)
        {
            if (p == null || p.IsYourPlayer)
            {
                continue;
            }

            string role;
            try
            {
                role = p.Profile.Info.Settings.Role.ToString();
            }
            catch (Exception e)
            {
                if (!_loggedRoleFetchError)
                {
                    _loggedRoleFetchError = true;
                    Plugin.Logger.LogWarning($"BossSense DEBUG: не смог прочитать Role у одного из игроков: {e.GetType().Name}: {e.Message}");
                }
                continue;
            }

            rolesSeen++;
            var dist0 = Vector3.Distance(myPos.Value, p.gameObject.transform.position);

            // Для близких (<=80м) логируем ВСЕГДА (не только по таймеру) и с ником —
            // ищем, можно ли отличить эскорт Black Division от обычных pmcUSEC/pmcBEAR
            // по нику, если роль у них совпадает с обычными PMC.
            if (dist0 <= 80f)
            {
                string nick = "?";
                try { nick = p.Profile.Info.Nickname; } catch { }
                Plugin.Logger.LogInfo($"BossSense DEBUG CLOSE: роль='{role}' ник='{nick}' дистанция={dist0:0.0}м");
            }
            else if (logThisTick && rolesSeen <= 10)
            {
                Plugin.Logger.LogInfo($"BossSense DEBUG: вижу роль '{role}', дистанция {dist0:0.0}м");
            }

            if (!Plugin.TargetRoles.Contains(role))
            {
                continue;
            }

            var dist = Vector3.Distance(myPos.Value, p.gameObject.transform.position);
            if (dist < nearestDist)
            {
                nearestDist = dist;
                nearestRole = role;
                foundTarget = true;
            }
        }

        if (logThisTick)
        {
            Plugin.Logger.LogInfo($"BossSense DEBUG: всего ролей осмотрено {rolesSeen}, цель найдена: {foundTarget}" +
                (foundTarget ? $", роль={nearestRole}, дистанция={nearestDist:0.0}м" : ""));
        }

        // Кулдаун считаем всегда, независимо от того, есть цель или нет —
        // иначе игрок мог бы "поставить его на паузу", отходя от цели.
        _cooldownTimer += 0.2f;

        if (!foundTarget)
        {
            StopHeartbeat();
            return;
        }

        float trigger = Plugin.TriggerDistance.Value;
        float heartbeatStart = Plugin.HeartbeatStartDistance.Value;
        float heartbeatEnd = Plugin.HeartbeatEndDistance.Value;
        float cooldown = Plugin.CooldownSeconds.Value;
        float detectionVol = Mathf.Clamp01(Plugin.DetectionVolume.Value);
        float contactVol = Mathf.Clamp01(Plugin.ContactVolume.Value);

        // Шаг 1: разовый райзер при входе в TriggerDistance, если кулдаун прошёл
        // и в этом цикле он ещё не срабатывал. Цикл/кулдаун считаются независимо от
        // DetectionEnabled — если звук "Обнаружение" выключен в настройках, сам цикл
        // (и последующий heartbeat "Контакт") всё равно продолжает работать, просто
        // без проигрывания этого конкретного звука.
        if (!_riserFiredThisCycle)
        {
            StopHeartbeat(); // до срабатывания райзера heartbeat молчит в любом случае

            if (_cooldownTimer >= cooldown && nearestDist <= trigger)
            {
                if (Plugin.DetectionEnabled.Value)
                {
                    _riserSource.PlayOneShot(_riserSource.clip, detectionVol);
                }
                _riserFiredThisCycle = true;
                _cooldownTimer = 0f;
                Plugin.Logger.LogInfo($"BossSense: райзер сработал (дистанция {nearestDist:0.0}м, роль {nearestRole})");
            }

            if (logThisTick)
            {
                Plugin.Logger.LogInfo($"BossSense DEBUG: ждём триггер — дистанция={nearestDist:0.0}м, " +
                    $"trigger={trigger:0}м, кулдаун={_cooldownTimer:0.0}/{cooldown:0}с");
            }
            return;
        }

        // Шаг 2: райзер в этом цикле уже прозвучал — ведём heartbeat по текущей дистанции.
        if (nearestDist <= heartbeatEnd)
        {
            // Шаг 3: вплотную — полностью тихо.
            StopHeartbeat();
        }
        else if (nearestDist <= heartbeatStart && Plugin.ContactEnabled.Value)
        {
            var denom = Mathf.Max(0.01f, heartbeatStart - heartbeatEnd);
            var progress = Mathf.Clamp01((heartbeatStart - nearestDist) / denom);
            var targetVolume = progress * contactVol;

            if (!_heartbeatSource.isPlaying)
            {
                _heartbeatSource.Play();
            }
            _heartbeatSource.volume = Mathf.Lerp(_heartbeatSource.volume, targetVolume, 0.3f);
        }
        else
        {
            // дальше 40м — heartbeat ещё/уже не нужен
            StopHeartbeat();
        }

        if (logThisTick)
        {
            Plugin.Logger.LogInfo($"BossSense DEBUG: heartbeat isPlaying={_heartbeatSource.isPlaying} " +
                $"volume={_heartbeatSource.volume:0.000} дистанция={nearestDist:0.0}м " +
                $"зона=[{heartbeatEnd:0}..{heartbeatStart:0}]м кулдаун={_cooldownTimer:0.0}/{cooldown:0}с");
        }

        // Шаг 4: кулдаун истёк — цикл свободен для нового срабатывания при следующем входе в TriggerDistance.
        if (_cooldownTimer >= cooldown)
        {
            _riserFiredThisCycle = false;
        }
    }

    private void StopHeartbeat()
    {
        if (_heartbeatSource == null)
        {
            return;
        }
        if (_heartbeatSource.isPlaying)
        {
            _heartbeatSource.Stop();
        }
        _heartbeatSource.volume = 0f;
    }

    private void StopAll()
    {
        StopHeartbeat();
        // Райзер — one-shot, его не обрываем: пусть доигрывает, если уже начал.
    }

    // Временная диагностика: безопасно считает элементы любой IEnumerable-коллекции,
    // не завязываясь на то, есть ли у неё .Count (IL2CPP-обёртки это не всегда дают напрямую).
    private static int CountSafe(System.Collections.IEnumerable seq)
    {
        int n = 0;
        foreach (var _ in seq) n++;
        return n;
    }
}
