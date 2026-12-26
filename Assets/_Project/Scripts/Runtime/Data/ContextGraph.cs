using System;
using PutMastera.Controls;
using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>Узел парного контекста (этап 10Г): где бойцы относительно друг друга.</summary>
    public enum ContextNode
    {
        None = 0,
        /// <summary>Клинч за шею лицом к лицу.</summary>
        ClinchControl = 1,
        /// <summary>Контроль со спины (зашёл за спину).</summary>
        BackControl = 2,
        /// <summary>Партер: сверху сбоку.</summary>
        GroundSide = 3,
        /// <summary>Партер: сверху верхом.</summary>
        GroundMount = 4,
        /// <summary>Окно ответа после парирования (этап 10Д): контролирующий выбирает контратаку, защитник ждёт окна перехвата.</summary>
        CounterOffer = 5,
    }

    /// <summary>Чем была угроза, на которую отвечают (этап 10Д): от этого зависит набор контратак.</summary>
    public enum ThreatKind
    {
        Any = 0,
        Hand = 1,
        Leg = 2,
        Weapon = 3,
    }

    /// <summary>Роль в паре: кто контролирует, кто защищается.</summary>
    public enum ContextRole
    {
        Controller = 0,
        Defender = 1,
    }

    /// <summary>Чем кончается навык.</summary>
    public enum ContextResult
    {
        /// <summary>Остаёмся в узле (удар в клинче, защита).</summary>
        Continue = 0,
        /// <summary>Переход в другой узел (заход за спину, смена позиции).</summary>
        Transition = 1,
        /// <summary>Разрыв контакта: оба отлетают и на миг скованы (вырвался, отпустил с толчком, серия коленями).</summary>
        EndPush = 2,
        /// <summary>Передать в бросок (ThrowData): обычный бросок или «на прогиб» с переходом в партер.</summary>
        HandOffThrow = 3,
        /// <summary>Роли меняются (перехват контроля, переворот в партере).</summary>
        ReverseRoles = 4,
        /// <summary>Добивающий приём в партере: защитник остаётся лежать, контролирующий встаёт.</summary>
        EndGround = 5,
        /// <summary>Выход из партера: оба встают.</summary>
        EndStandUp = 6,
        /// <summary>Контратака сбивает с ног (подсечка, жёсткий ответ): защитник падает, контролирующий свободен.</summary>
        EndKnockdown = 7,
    }

    [Serializable]
    public struct ContextNodeInfo
    {
        public ContextNode node;
        public string displayName;
        [Tooltip("Расстояние между бойцами в узле, м (по X).")]
        public float distance;
        [Tooltip("Узел в партере: защитник лежит, контролирующий на коленях.")]
        public bool ground;
        [Tooltip("Узел длится не дольше, кадры; потом контакт рвётся (защита от бесконечного удержания).")]
        public int maxFrames;
        public AnimationClip controllerHold;
        public AnimationClip defenderHold;
    }

    /// <summary>
    /// Контекстный навык: что делает кнопка A/B/X/Y в узле для своей роли. Игровая условная механика:
    /// время, урон, выносливость, окна защиты и результат — в данных; ИИ и игрок пользуются одними и теми же.
    /// </summary>
    [Serializable]
    public class ContextSkill
    {
        public string displayName = "Навык";
        public ContextNode node;
        public ContextRole role;
        [Tooltip("SlotA / SlotB / SlotX / SlotY (клавиатура: J / K / L / Space).")]
        public FighterButtons slot = FighterButtons.SlotA;
        [Min(1)] public int durationFrames = 20;
        [Tooltip("Кадры навыка, на которых проходит удар (пусто — без урона).")]
        public int[] hitFrames;
        public float damagePerHit;
        public float staminaCost;
        public ContextResult result;
        [Tooltip("Для Transition — куда.")]
        public ContextNode nextNode;
        [Tooltip("Для HandOffThrow — какой бросок.")]
        public ThrowData throwData;
        [Tooltip("Атакующий навык контролирующего: считается в лимит действий сессии, стоимость растёт.")]
        public bool offensive;
        [Tooltip("Навык защитника, который прерывает навык контролирующего, если тот ещё в окне защиты.")]
        public bool interrupts;
        [Tooltip("Окно защиты / перехвата: с этого кадра навыка (0 — с начала) …")]
        public int defenseWindowStart;
        [Tooltip("… до этого кадра навык контролирующего может прервать защитник (вырваться, перехватить инициативу).")]
        public int defenseWindowFrames = 10;
        [Tooltip("Контратака — только против такой угрозы (Any — против любой): перехват кика — ответ на удар ногой.")]
        public ThreatKind threat;
        [Tooltip("Чем бьёт сам навык — угроза для ответного перехвата (рука, нога, оружие).")]
        public ThreatKind kind;
        [Tooltip("Один раз за сессию (перехват контроля и т. п.).")]
        public bool oncePerSession;
        [Tooltip("Защита «закрылся»: столько кадров урон по нему вдвое меньше.")]
        public int guardFrames;
        [Header("Анимация")]
        public AnimationClip ownerClip;
        public AnimationClip targetClip;
        [Tooltip("Клип владельца повторяется столько раз за навык (серия коленями из одного колена).")]
        [Min(1)] public int ownerClipRepeats = 1;
        [Tooltip("Клип владельца — только руки и корпус (поверх позы узла: на коленях в партере).")]
        public bool ownerUpperBodyOnly;
        [Tooltip("Предложено (A/B в клинче, раскладка партера) — ждёт подтверждения владельца.")]
        public bool proposal;
    }

    /// <summary>
    /// Граф контекстов стиля (этап 10Г): узлы клинча и партера, навыки по кнопкам и ролям, лимиты сессии.
    /// Владелец меняет навыки A/B без кода — правкой ассета.
    /// </summary>
    [CreateAssetMenu(fileName = "ContextGraph", menuName = "Путь мастера/Context Graph")]
    public sealed class ContextGraph : ScriptableObject
    {
        [Header("Вход в клинч (RB + LB)")]
        [Tooltip("Замах захвата: в эти кадры его можно перебить ударом.")]
        [Min(1)] public int enterStartupFrames = 7;
        [Tooltip("Промах (соперник вне дистанции или неуязвим): столько кадров открыт.")]
        [Min(1)] public int enterWhiffFrames = 18;
        [Tooltip("Дистанция захвата в клинч, м.")]
        public float enterRange = 0.95f;
        public float enterStaminaCost = 6f;
        public AnimationClip enterClip;

        [Header("Лимиты сессии")]
        [Tooltip("Сколько атакующих навыков контролирующий может сделать за одну сессию.")]
        [Min(1)] public int maxOffensiveActions = 3;
        [Tooltip("Насколько дорожает каждый следующий атакующий навык (0,3 = +30 %).")]
        public float costGrowth = 0.3f;
        [Header("Взаимные контратаки (этап 10Д)")]
        [Tooltip("Сколько раз за одну цепочку инициатива может перейти к другому (перехватов). Подбирается тестами.")]
        [Min(0)] public int maxReversals = 3;
        [Tooltip("Насколько дорожает каждый следующий перехват (0,5 = +50 %).")]
        public float reversalCostGrowth = 0.5f;

        public ContextNodeInfo[] nodes;
        public ContextSkill[] skills;

        public bool TryGetNode(ContextNode node, out ContextNodeInfo info)
        {
            if (nodes != null)
            {
                foreach (var n in nodes)
                {
                    if (n.node == node)
                    {
                        info = n;
                        return true;
                    }
                }
            }

            info = default;
            return false;
        }

        public ContextSkill Find(ContextNode node, ContextRole role, FighterButtons slot)
        {
            if (skills == null)
                return null;
            foreach (var s in skills)
            {
                if (s != null && s.node == node && s.role == role && s.slot == slot)
                    return s;
            }

            return null;
        }

        /// <summary>
        /// Тот же слот той же роли в другом узле — чтобы объяснить, почему здесь недоступно. Сначала — узлы того же рода
        /// (партер ищет в партере, стойка — в стойке): «удушающий — нужна позиция верхом», а не «колени — нужен клинч».
        /// </summary>
        public ContextSkill FindElsewhere(ContextNode node, ContextRole role, FighterButtons slot)
        {
            // Окно ответа — отдельный мир: туда и оттуда подсказки «нужна позиция» не ведут.
            if (skills == null || node == ContextNode.CounterOffer)
                return null;
            TryGetNode(node, out var here);
            ContextSkill other = null;
            foreach (var s in skills)
            {
                if (s == null || s.node == node || s.node == ContextNode.CounterOffer || s.role != role || s.slot != slot)
                    continue;
                if (TryGetNode(s.node, out var there) && there.ground == here.ground)
                    return s;
                other ??= s;
            }

            return other;
        }
    }
}
