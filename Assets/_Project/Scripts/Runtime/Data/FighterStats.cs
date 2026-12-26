using UnityEngine;

namespace PutMastera.Data
{
    /// <summary>Характеристики бойца. Один ассет на тип бойца (герой, противник с посохом и т.д.).</summary>
    [CreateAssetMenu(fileName = "FighterStats", menuName = "Путь мастера/Fighter Stats")]
    public sealed class FighterStats : ScriptableObject
    {
        [Header("Имя")]
        public string displayName = "Боец";

        [Header("Здоровье и выносливость")]
        [Min(1f)] public float maxHealth = 100f;
        [Min(1f)] public float maxStamina = 100f;
        [Tooltip("Сколько выносливости восстанавливается за секунду.")]
        [Min(0f)] public float staminaRegenPerSecond = 25f;
        [Tooltip("Пауза перед восстановлением после траты, в кадрах симуляции (60 = 1 секунда).")]
        [Min(0)] public int staminaRegenDelayFrames = 36;

        [Header("Передвижение, м/с")]
        [Min(0f)] public float walkForwardSpeed = 2.2f;
        [Tooltip("Шаг назад обычно медленнее шага вперёд.")]
        [Min(0f)] public float walkBackwardSpeed = 1.6f;

        [Header("Прыжок")]
        [Tooltip("Высота прыжка, м.")]
        [Min(0.1f)] public float jumpHeight = 1.3f;
        [Tooltip("Время в воздухе, кадры симуляции.")]
        [Min(10)] public int jumpAirFrames = 42;
        [Min(0f)] public float jumpForwardSpeed = 3.2f;
        [Min(0f)] public float jumpBackwardSpeed = 2.6f;
        [Tooltip("Присадка перед отрывом, кадры. В это время ещё можно выбрать направление прыжка.")]
        [Min(1)] public int preJumpFrames = 4;
        [Tooltip("Пауза после приземления, кадры.")]
        [Min(0)] public int landingFrames = 5;

        [Header("Рывок (двойное нажатие вперёд)")]
        [Min(0f)] public float dashDistance = 1.6f;
        [Min(1)] public int dashFrames = 12;
        [Min(0)] public int dashRecoveryFrames = 6;
        [Min(0f)] public float dashStaminaCost = 6f;
        [Tooltip("Максимум кадров между двумя нажатиями.")]
        [Min(2)] public int doubleTapWindowFrames = 14;

        [Header("Уклонение (Space)")]
        [Min(0f)] public float dodgeDistance = 1.4f;
        [Min(1)] public int dodgeFrames = 16;
        [Tooltip("С какого кадра уклонения боец неуязвим.")]
        [Min(0)] public int dodgeInvulnerableStart = 2;
        [Tooltip("До какого кадра (не включая) боец неуязвим.")]
        [Min(0)] public int dodgeInvulnerableEnd = 12;
        [Min(0)] public int dodgeRecoveryFrames = 8;
        [Min(0f)] public float dodgeStaminaCost = 15f;

        [Header("Блок (Shift; в приседе — от низких)")]
        [Tooltip("Выносливость за удар в блок = урон удара × это число. Не хватает — пробитие блока.")]
        [Min(0f)] public float blockStaminaMultiplier = 1.2f;
        [Tooltip("Отталкивание в блоке относительно отталкивания при попадании.")]
        [Range(0f, 2f)] public float blockPushbackScale = 0.8f;
        [Tooltip("Сколько кадров боец беззащитен после пробития блока.")]
        [Min(1)] public int guardBreakFrames = 45;

        [Header("Парирование (L; в приседе — от низких)")]
        [Tooltip("С какого кадра парирование ловит удар.")]
        [Min(0)] public int parryWindowStart = 2;
        [Tooltip("До какого кадра (не включая) парирование ловит удар.")]
        [Min(1)] public int parryWindowEnd = 9;
        [Tooltip("Полная длительность парирования, кадры. После окна боец открыт — промах наказуем.")]
        [Min(1)] public int parryTotalFrames = 24;
        [Min(0f)] public float parryStaminaCost = 5f;
        [Tooltip("На сколько кадров теряет равновесие тот, кого парировали.")]
        [Min(1)] public int parryStaggerFrames = 34;
        [Tooltip("Сколько выносливости возвращает удачное парирование.")]
        [Min(0f)] public float parryStaminaReward = 10f;
        [Tooltip("Окно контратаки после удачного парирования, кадры: удар, начатый в нём, — контратака.")]
        [Min(0)] public int parryCounterWindowFrames = 30;

        [Header("Падение и подъём")]
        [Tooltip("Сколько кадров лежит после подсечки (после броска — из данных броска).")]
        [Min(1)] public int sweepKnockdownFrames = 36;
        [Tooltip("Длительность подъёма, кадры.")]
        [Min(1)] public int getUpFrames = 28;
        [Tooltip("Сколько первых кадров подъёма боец неуязвим (нельзя добить встающего).")]
        [Min(0)] public int getUpInvulnerableFrames = 20;
        [Tooltip("Скованность обоих бойцов после того, как защитник вырвался из захвата, кадры.")]
        [Min(0)] public int throwTechStunFrames = 14;

        [Header("Тело")]
        [Tooltip("Половина ширины тела для расталкивания бойцов, м.")]
        [Min(0.05f)] public float pushboxHalfWidth = 0.35f;
        [Tooltip("Половина ширины зоны, по которой можно попасть (hurtbox), м.")]
        [Min(0.05f)] public float hurtboxHalfWidth = 0.3f;
        [Tooltip("Рост стоя, м.")]
        [Min(0.5f)] public float standingHeight = 1.8f;
        [Tooltip("Рост в приседе, м. Высокие удары выше этого проходят сверху.")]
        [Min(0.3f)] public float crouchingHeight = 1.15f;

        [Header("Зоны тела (этап 10В), доли высоты хёртбокса")]
        [Tooltip("Стоя: корпус начинается с этой доли (ниже — ноги). Замер по тазу боевой стойки: 0,82 м из 1,8.")]
        [Range(0f, 1f)] public float bodyZoneFrom = 0.455f;
        [Tooltip("Стоя: голова начинается с этой доли. Замер по шее: 1,39 м из 1,8.")]
        [Range(0f, 1f)] public float headZoneFrom = 0.775f;
        [Tooltip("В приседе: корпус с этой доли. Замер по тазу: 0,50 м из 1,15.")]
        [Range(0f, 1f)] public float crouchBodyZoneFrom = 0.43f;
        [Tooltip("В приседе: голова с этой доли. Замер по шее: 1,03 м из 1,15.")]
        [Range(0f, 1f)] public float crouchHeadZoneFrom = 0.9f;

        [Header("Визуал")]
        [Tooltip("Скорость разворота модели к сопернику, градусов в секунду. Логика поворачивается сразу, модель — плавно.")]
        [Min(1f)] public float visualTurnSpeed = 900f;
    }
}
