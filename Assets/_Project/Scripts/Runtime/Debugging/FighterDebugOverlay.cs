using PutMastera.AI;
using PutMastera.Cameras;
using PutMastera.Controls;
using PutMastera.Core;
using PutMastera.Fighters;
using PutMastera.Fighters.States;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PutMastera.Debugging
{
    /// <summary>
    /// Отладочная панель: состояние, ресурсы, ввод и решения ИИ каждого бойца, итог боя.
    /// F1 — показать/скрыть, F2 — проверочная тряска камеры, F3 — плавная анимация вкл/выкл, F5 — начать бой заново, F6 — ИИ вкл/выкл,
    /// F7 — следующая сложность ИИ, F8 — автобой (героем управляет ИИ), F9 — вид: человек → манекен → капсулы.
    /// </summary>
    public sealed class FighterDebugOverlay : MonoBehaviour
    {
        [SerializeField] private FightSimulation simulation;
        [SerializeField] private FightCamera fightCamera;
        [SerializeField] private bool visible = true;

        /// <summary>Панель F1 показана (по ней же — отладка контакта, ContactDebugView).</summary>
        public bool Visible => visible;
        [Tooltip("Профили ИИ, между которыми переключает F7 (по кругу).")]
        [SerializeField] private AiProfile[] difficulties;
        [Tooltip("Профиль ИИ, который управляет героем в автобое (F8).")]
        [SerializeField] private AiProfile autoplayProfile;

        private GUIStyle style;
        private GUIStyle bannerStyle;
        private GUIStyle callStyle;
        private string callout;
        private float calloutUntil;

        private void OnEnable()
        {
            if (simulation == null)
                return;
            simulation.HitLanded += OnHit;
            simulation.ThrowLanded += OnThrow;
            simulation.ThrowTeched += OnTech;
            simulation.ContextHitLanded += OnContextHit;
        }

        private void OnDisable()
        {
            if (simulation == null)
                return;
            simulation.HitLanded -= OnHit;
            simulation.ThrowLanded -= OnThrow;
            simulation.ThrowTeched -= OnTech;
            simulation.ContextHitLanded -= OnContextHit;
        }

        // Ввод геймпада (этап 10Б): аккорд RB + LB и пустые слоты — читаемые сообщения вместо «тишины».
        private void Start()
        {
            if (simulation == null)
                return;
            foreach (var fighter in simulation.Fighters)
            {
                if (fighter == null)
                    continue;
                fighter.ClinchRequested += inRange => Callout(inRange
                    ? "<color=#7FDBFF>КЛИНЧ</color>"
                    : "<color=#AAAAAA>КЛИНЧ: МИМО</color>");
                // Клинч и партер (этап 10Г).
                fighter.ContextRefused += (slot, reason) => Callout($"<color=#AAAAAA>{slot.ToString().Replace("Slot", "")}: {reason}</color>");
                if (fighter == simulation.Fighters[0])
                {
                    fighter.PairStarted += session => Callout(session.NodeInfo.ground ? "<color=#FFD54A>ПАРТЕР</color>" : "<color=#7FDBFF>КЛИНЧ</color>");
                    fighter.PairFinished += (session, result) => Callout(ResultText(result));
                }
                fighter.UnassignedPressed += (slot, modifier) => Callout(
                    $"<color=#AAAAAA>{(modifier == Data.BindingModifier.None ? "" : modifier + " + ")}{slot.ToString().Replace("Slot", "")}: не назначено</color>");
            }
        }

        private static string ResultText(Data.ContextResult result)
        {
            switch (result)
            {
                case Data.ContextResult.EndPush: return "<color=#AAAAAA>КОНТАКТ РАЗОРВАН</color>";
                case Data.ContextResult.EndGround: return "<color=#FF9F43>ПРИЁМ В ПАРТЕРЕ</color>";
                case Data.ContextResult.EndStandUp: return "<color=#AAAAAA>ВСТАЛИ</color>";
                default: return null;
            }
        }

        private void OnContextHit(Fighters.ContextHitInfo hit) =>
            Callout($"{hit.Skill.displayName}{(hit.Guarded ? " <color=#7FDBFF>(закрылся)</color>" : "")}");

        private void OnThrow(ThrowInfo info) =>
            Callout(info.Counter ? $"<color=#FFD54A>ПЕРЕНАПРАВЛЕНИЕ</color>" : $"БРОСОК: {info.Throw.displayName}");

        private void OnTech(Fighters.Fighter thrower, Fighters.Fighter escaped) =>
            Callout("<color=#7FDBFF>ВЫРВАЛСЯ</color>");

        private void Callout(string text)
        {
            if (text == null)
                return;
            callout = text;
            calloutUntil = Time.unscaledTime + 1.1f;
        }

        /// <summary>Крупная надпись о важном событии (временно, до настоящего интерфейса).</summary>
        private void OnHit(HitInfo hit)
        {
            string text = null;
            if (hit.Outcome == Combat.DefenseOutcome.Parried)
                text = "<color=#FFD54A>ПАРИРОВАНИЕ</color>";
            else if (hit.Outcome == Combat.DefenseOutcome.GuardBreak)
                text = "<color=#FF5A4A>БЛОК ПРОБИТ</color>";
            else if (hit.Outcome == Combat.DefenseOutcome.Hit && hit.Move.knocksDown && !hit.Defeated)
                text = "<color=#FF9F43>СБИТ С НОГ</color>";
            else if (hit.ParryCounter)
                text = $"<color=#FFD54A>КОНТРАТАКА</color>{(hit.ComboNumber > 1 ? $"  ×{hit.ComboNumber}" : "")}";
            else if (hit.CounterHit)
                text = "<color=#7FDBFF>КОНТРУДАР!</color>";
            else if (hit.ComboBroken)
                text = "<color=#FF9F43>СЕРИЯ ПРЕРВАНА</color>";
            else if (hit.ComboNumber >= 2)
                text = $"СЕРИЯ ×{hit.ComboNumber}";

            if (text == null)
                return;
            callout = text;
            calloutUntil = Time.unscaledTime + 1.1f;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f1Key.wasPressedThisFrame)
                visible = !visible;
            // F10 — тренировка контратак (этап 10Д): ИИ всегда перехватывает в начале окна. Только редактор / отладочная сборка.
            if (keyboard.f10Key.wasPressedThisFrame && (Application.isEditor || Debug.isDebugBuild) && simulation != null)
            {
                var on = false;
                foreach (var f in simulation.Fighters)
                {
                    if (f != null && f.InputSource is AiInputSource ai)
                    {
                        ai.TrainingCounters = !ai.TrainingCounters;
                        on |= ai.TrainingCounters;
                    }
                }

                Callout(on ? "<color=#FFD54A>ТРЕНИРОВКА КОНТРАТАК: ИИ всегда перехватывает</color>" : "тренировка контратак выключена");
            }

            // F3 — плавная анимация вкл/выкл (сравнить с прежней). Только визуал.
            if (keyboard.f3Key.wasPressedThisFrame && simulation != null)
            {
                simulation.SmoothAnimation = !simulation.SmoothAnimation;
                Callout(simulation.SmoothAnimation ? "<color=#7FDBFF>ПЛАВНАЯ АНИМАЦИЯ</color>" : "прежняя анимация (для сравнения)");
            }

            if (keyboard.f2Key.wasPressedThisFrame && fightCamera != null)
                fightCamera.Shake(0.15f, 0.35f);
            if (keyboard.f5Key.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            if (keyboard.f6Key.wasPressedThisFrame)
                ToggleAi();
            if (keyboard.f7Key.wasPressedThisFrame)
                CycleDifficulty();
            if (keyboard.f8Key.wasPressedThisFrame)
                ToggleAutoplay();
            if (keyboard.f9Key.wasPressedThisFrame)
                ToggleCapsules();
        }

        /// <summary>F9: вид по кругу — человек → манекен → отладочные капсулы (логика боя не меняется).</summary>
        public void ToggleCapsules()
        {
            if (simulation == null)
                return;
            foreach (var fighter in simulation.Fighters)
            {
                var visualSwitch = fighter != null ? fighter.GetComponentInChildren<FighterVisualSwitch>(true) : null;
                if (visualSwitch != null)
                    visualSwitch.Cycle();
            }
        }

        /// <summary>Автобой: героем управляет ИИ (смотреть бой ИИ против ИИ, проверять баланс). Повторное F8 — вернуть управление.</summary>
        public void ToggleAutoplay()
        {
            if (simulation == null)
                return;
            foreach (var fighter in simulation.Fighters)
            {
                var player = fighter != null ? fighter.GetComponent<PlayerInputSource>() : null;
                if (player == null)
                    continue;

                if (ReferenceEquals(fighter.InputSource, player))
                {
                    // Без ??: в редакторе GetComponent возвращает «поддельный null», который ?? не видит.
                    var ai = fighter.GetComponent<AiInputSource>();
                    if (ai == null)
                        ai = fighter.gameObject.AddComponent<AiInputSource>();
                    if (ai.Profile == null)
                        ai.SetProfile(autoplayProfile);
                    fighter.SetInputSource(ai);
                }
                else
                {
                    fighter.SetInputSource(player);
                }
            }
        }

        private void CycleDifficulty()
        {
            if (simulation == null || difficulties == null || difficulties.Length == 0)
                return;
            foreach (var fighter in simulation.Fighters)
            {
                var ai = fighter != null ? fighter.GetComponent<AiInputSource>() : null;
                // Сложность меняем только сопернику: у героя в автобое свой профиль.
                if (ai == null || fighter.GetComponent<PlayerInputSource>() != null)
                    continue;
                var index = System.Array.IndexOf(difficulties, ai.Profile);
                ai.SetProfile(difficulties[(index + 1) % difficulties.Length]);
            }
        }

        private void ToggleAi()
        {
            if (simulation == null)
                return;
            foreach (var fighter in simulation.Fighters)
            {
                var ai = fighter != null ? fighter.GetComponent<AiInputSource>() : null;
                if (ai != null)
                    ai.AiEnabled = !ai.AiEnabled;
            }
        }

        private static string StateDetails(FighterState state)
        {
            switch (state)
            {
                case PairedState paired when paired.Session != null:
                {
                    var ses = paired.Session;
                    var me = ses.Controller.StateMachine.Current == state ? "контроль" : "защита";
                    return $" — {ses.NodeInfo.displayName}, {me}, осталось {ses.FramesLeft} кадр.";
                }
                case ClinchEnterState enter:
                    return enter.Whiffed ? " — клинч мимо" : " — захват в клинч";
                case AttackState attack when attack.Move != null:
                    var move = attack.Move;
                    var frame = attack.FramesInState;
                    var phase = move.IsStartup(frame) ? "замах" : move.IsActive(frame) ? "<color=#FF5050>активно</color>" : "восстановление";
                    var hit = attack.HasHit ? ", попал" : "";
                    var chain = attack.ChainLength > 1 ? $", звено {attack.ChainLength}" : "";
                    var counter = attack.IsCounterAttack ? " <color=#FFD54A>[контратака]</color>" : "";
                    var canChain = attack.CanChainNow ? " <color=#7CFC00>можно продолжить</color>" : "";
                    return $" — {move.displayName}: {phase} {frame + 1}/{move.TotalFrames}{hit}{chain}{counter}{canChain}";
                case StunState stun:
                    return $" — осталось {Mathf.Max(0, stun.RemainingFrames)} кадр.";
                case GrabState grab when grab.Throw != null:
                    return grab.Whiffed ? " — <color=#FF5A4A>промах захвата</color>" : $" — захват: {grab.Throw.displayName}";
                case ThrowingState throwing when throwing.Throw != null:
                    return $" — {throwing.Throw.displayName} {throwing.FramesInState + 1}/{throwing.Throw.TotalAttackerFrames}"
                           + (throwing.IsCounter ? " <color=#FFD54A>[контратака]</color>" : "");
                case KnockdownState _:
                    return " — лежит";
                case GetUpState getUp:
                    return getUp.IsInvulnerable ? " — встаёт (неуязвим)" : " — встаёт";
                case ParryState parry:
                    return parry.IsWindowOpen ? " — <color=#FFD54A>окно открыто</color>" : " — окно закрыто";
                case BlockState _:
                    return state.IsLowProfile ? " — низкий" : " — высокий";
                default:
                    return "";
            }
        }

        private static string ControlLine(Fighter fighter)
        {
            if (!(fighter.InputSource is AiInputSource ai))
                return $"Ввод: {fighter.CurrentInput}";

            var profileName = ai.Profile != null ? ai.Profile.name : "нет профиля";
            return ai.AiEnabled
                ? $"ИИ [{profileName}]: {ai.LastDecision}"
                : $"ИИ [{profileName}]: <color=#FFD700>выключен (F6)</color>";
        }

        private void OnGUI()
        {
            if (simulation == null)
                return;

            DrawResultBanner();
            DrawCallout();

            if (!visible)
                return;

            style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 14,
                richText = true,
                padding = new RectOffset(10, 10, 8, 8),
            };

            var fighters = simulation.Fighters;
            var header = $"Кадр симуляции: {simulation.Frame}   FPS: {1f / Time.smoothDeltaTime:0}";
            if (simulation.IsInHitstop)
                header += "   <b>HITSTOP</b>";
            if (fighters.Length >= 2 && fighters[0] != null && fighters[1] != null && fighters[0].Motor != null && fighters[1].Motor != null)
                header += $"   Дистанция: {Mathf.Abs(fighters[0].Motor.Position.x - fighters[1].Motor.Position.x):0.00} м";

            const float lineBox = 34f;
            const float width = 620f;
            var y = 10f;
            GUI.Box(new Rect(10, y, width, lineBox), header, style);
            y += lineBox + 6f;

            foreach (var fighter in fighters)
            {
                if (fighter == null || fighter.StateMachine == null)
                    continue;

                var state = fighter.StateMachine.Current;
                var res = fighter.Resources;
                var pos = fighter.Motor.Position;
                var invulnerable = fighter.IsInvulnerable ? "   <color=#7CFC00><b>НЕУЯЗВИМ</b></color>" : "";
                if (fighter.IsParryCounterOpen)
                    invulnerable += $"   <color=#FFD54A>окно контратаки {fighter.ParryCounterFramesLeft}</color>";
                if (state is HitstunState && fighter.Combo.HitCount >= 2)
                    invulnerable += $"   <color=#FF9F43>получает серию ×{fighter.Combo.HitCount} ({fighter.Combo.TotalDamage:0} урона)</color>";
                var text =
                    $"<b>{fighter.Stats.displayName}</b>\n" +
                    $"Состояние: {state.Id}{StateDetails(state)}{invulnerable}\n" +
                    $"Здоровье: {res.Health:0}/{res.MaxHealth:0}   Выносливость: {res.Stamina:0}/{res.MaxStamina:0}\n" +
                    $"Смотрит: {(fighter.Motor.Facing > 0 ? "вправо" : "влево")}   X: {pos.x:0.00}   Y: {pos.y:0.00}\n" +
                    ControlLine(fighter);
                GUI.Box(new Rect(10, y, width, 112), text, style);
                y += 118f;
            }

            GUI.Box(new Rect(10, y, width, lineBox * 2f), "F1 панель  F2 тряска  F3 плавность  F5 заново  F6 ИИ  F7 сложность  F8 автобой\nF9 вид  F10 тренировка контратак  F11 качество", style);
        }

        private void DrawCallout()
        {
            if (callout == null || Time.unscaledTime > calloutUntil)
                return;

            callStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                richText = true,
            };
            GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 60), callout, callStyle);
        }

        /// <summary>Временный итог боя (настоящий экран — этап 11–12). Игрок — боец с PlayerInputSource.</summary>
        private void DrawResultBanner()
        {
            Fighter player = null, defeated = null;
            foreach (var fighter in simulation.Fighters)
            {
                if (fighter == null || fighter.Resources == null)
                    continue;
                if (fighter.GetComponent<PlayerInputSource>() != null)
                    player = fighter;
                if (fighter.IsDefeated)
                    defeated = fighter;
            }

            if (defeated == null)
                return;

            bannerStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 56,
                fontStyle = FontStyle.Bold,
                richText = true,
            };

            var won = player != null && defeated != player;
            var title = won ? "<color=#FFD54A>ПОБЕДА</color>" : "<color=#FF5A4A>ПОРАЖЕНИЕ</color>";
            var rect = new Rect(0, Screen.height * 0.25f, Screen.width, 140);
            GUI.Label(rect, $"{title}\n<size=22>F5 — ещё раз</size>", bannerStyle);
        }
    }
}
