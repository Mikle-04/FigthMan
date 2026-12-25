using System;
using PutMastera.Combat;
using PutMastera.Controls;
using PutMastera.Data;
using PutMastera.Fighters.States;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>
    /// Боец: связывает источник ввода, состояния, мотор и ресурсы.
    /// Своего FixedUpdate нет — тик идёт из FightSimulation, чтобы порядок обработки бойцов был всегда одинаковым.
    /// </summary>
    [RequireComponent(typeof(FighterMotor))]
    public sealed class Fighter : MonoBehaviour
    {
        [SerializeField] private FighterStats stats;
        [Tooltip("Боевой стиль: набор приёмов. Пусто — боец не атакует.")]
        [SerializeField] private MartialArtStyle style;
        [SerializeField] private Fighter opponent;

        private IFighterInputSource inputSource;

        public FighterStats Stats => stats;
        public MartialArtStyle Style => style;
        public Fighter Opponent => opponent;
        public FighterMotor Motor { get; private set; }
        public FighterResources Resources { get; private set; }
        public FighterStateMachine StateMachine { get; private set; }
        public InputBuffer InputBuffer { get; } = new InputBuffer();
        public DirectionTapDetector DirectionTaps { get; } = new DirectionTapDetector();

        /// <summary>Неуязвим ли боец в текущем кадре (решает состояние).</summary>
        public bool IsInvulnerable => StateMachine.Current.IsInvulnerable;

        public bool IsDefeated => Resources.IsDefeated;

        public float PushboxHalfWidth => stats.pushboxHalfWidth;

        /// <summary>Зона, по которой можно попасть. В низкой стойке ниже.</summary>
        public CombatBox Hurtbox
        {
            get
            {
                var height = StateMachine.Current.IsLowProfile ? stats.crouchingHeight : stats.standingHeight;
                var p = Motor.Position;
                return CombatBox.FromBottom(p.x, p.y, stats.hurtboxHalfWidth, height);
            }
        }

        /// <summary>Ввод текущего кадра симуляции.</summary>
        public FighterInputFrame CurrentInput { get; private set; }

        /// <summary>Номер текущего кадра симуляции (для буфера ввода и frame data).</summary>
        public int SimulationFrame { get; private set; }

        /// <summary>Ввод «к сопернику»: +1 вперёд, -1 назад, 0 нет.</summary>
        public int RelativeMoveDirection => CurrentInput.MoveDirection * Motor.Facing;

        /// <summary>По бойцу попали (приём, был ли этот удар победным). Для визуала и звука.</summary>
        public event Action<MoveData, bool> HitReceived;

        private void Awake()
        {
            Motor = GetComponent<FighterMotor>();

            if (stats == null)
            {
                Debug.LogError($"{name}: не назначен FighterStats.", this);
                stats = ScriptableObject.CreateInstance<FighterStats>();
            }

            inputSource = GetComponent<IFighterInputSource>();
            if (inputSource == null)
                Debug.LogWarning($"{name}: нет компонента с IFighterInputSource — боец будет стоять.", this);

            Motor.Configure(stats);
            Resources = new FighterResources(stats.maxHealth, stats.maxStamina);

            StateMachine = new FighterStateMachine();
            StateMachine.Register(new IdleState(this));
            StateMachine.Register(new WalkState(this));
            StateMachine.Register(new CrouchState(this));
            StateMachine.Register(new JumpState(this));
            StateMachine.Register(new DashState(this));
            StateMachine.Register(new DodgeState(this));
            StateMachine.Register(new AttackState(this));
            StateMachine.Register(new HitstunState(this));
            StateMachine.Register(new DefeatedState(this));
            StateMachine.ChangeState(FighterStateId.Idle);
        }

        private void Start()
        {
            FaceOpponent();
            Motor.SnapVisual();
        }

        /// <summary>Один кадр симуляции. Вызывается только FightSimulation.</summary>
        public void SimulationTick(int frame, float deltaTime)
        {
            SimulationFrame = frame;
            CurrentInput = inputSource?.Sample() ?? FighterInputFrame.Neutral;
            InputBuffer.Record(CurrentInput.Pressed, frame);
            DirectionTaps.Record(CurrentInput.MoveDirection, frame);

            if (StateMachine.Current.AllowsAutoFacing)
                FaceOpponent();

            StateMachine.Tick();
            Motor.SimulateStep(deltaTime);
            Resources.TickStaminaRegen(stats.staminaRegenPerSecond * deltaTime, stats.staminaRegenDelayFrames);
        }

        /// <summary>
        /// Попадание по бойцу: урон и оглушение (или поражение). Прерывает любое текущее действие.
        /// attackerFacing — куда смотрит атакующий, в эту сторону боец отлетает.
        /// </summary>
        public void ReceiveHit(MoveData move, int attackerFacing)
        {
            if (IsDefeated)
                return; // по лежащему не бьём: иначе оглушение «поднимет» его

            var defeated = Resources.ApplyDamage(move.damage);
            if (defeated)
            {
                StateMachine.ChangeState(FighterStateId.Defeated);
            }
            else
            {
                StateMachine.Get<HitstunState>().Setup(move, attackerFacing, StateMachine.Current.IsLowProfile);
                StateMachine.ChangeState(FighterStateId.Hitstun);
            }

            HitReceived?.Invoke(move, defeated);
        }

        private void FaceOpponent()
        {
            if (opponent == null)
                return;
            var dx = opponent.Motor.Position.x - Motor.Position.x;
            if (Mathf.Abs(dx) > 0.01f)
                Motor.SetFacing(dx > 0f ? 1 : -1);
        }
    }
}
