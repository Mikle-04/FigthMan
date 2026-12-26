using PutMastera.Controls;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Fighters.States
{
    /// <summary>
    /// Бросающий. Каждый кадр ставит обоих бойцов по кривым ThrowData — синхронность гарантирована симуляцией.
    /// Первые techWindowFrames кадров защитник может вырваться (J + K). На releaseFrame — урон и падение защитника.
    /// </summary>
    public sealed class ThrowingState : FighterState
    {
        private float startX;
        private int facing;

        public ThrowingState(Fighter fighter) : base(fighter) { }

        public override FighterStateId Id => FighterStateId.Throwing;

        public override bool AllowsAutoFacing => false;

        public override bool IsThrowable => false;

        /// <summary>Пока бросок не завершён, бросающего не достать (бой один на один).</summary>
        public override bool IsInvulnerable => !Released;

        public ThrowData Throw { get; private set; }

        public Fighter Target { get; private set; }

        public bool IsCounter { get; private set; }

        public bool Released { get; private set; }

        public void Setup(Fighter target, ThrowData data, bool counter)
        {
            Target = target;
            Throw = data;
            IsCounter = counter;
        }

        public override void Enter()
        {
            Fighter.InputBuffer.BeginContext(); // нажатия до/во время броска не «просачиваются» дальше
            Released = false;
            startX = Fighter.Motor.Position.x;
            facing = Fighter.Motor.Facing;
            Fighter.Motor.Kinematic = true;
        }

        public override void Exit()
        {
            Fighter.InputBuffer.BeginContext(); // нажатия до/во время броска не «просачиваются» дальше
            Fighter.Motor.Kinematic = false;
            Fighter.Motor.ReleaseVisualYaw(); // развернулся спиной в броске — остаётся лицом к упавшему
        }

        public override void Tick()
        {
            var frame = FramesInState;

            if (Throw.attackerTurns)
            {
                // Разворот спиной к сопернику (через бедро): модель плавно поворачивается, симуляция — нет.
                var turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Throw.attackerTurnSpan.x, Throw.attackerTurnSpan.y, Throw.Progress(frame)));
                Fighter.Motor.VisualYawOffset = 180f * turn;
            }

            if (!Released)
            {
                if (!IsCounter && frame < Throw.techWindowFrames
                    && Target.InputBuffer.TryConsumePair(FighterButtonGroups.HandPresses, FighterButtonGroups.LegPresses, Fighter.SimulationFrame))
                {
                    Fighter.TechThrow(Target);
                    return;
                }

                var t = Throw.Progress(frame);
                var attackerX = startX + facing * Throw.attackerForward.Evaluate(t);
                Fighter.Motor.SetPosition(attackerX, 0f);
                Target.Motor.SetPosition(attackerX + facing * Throw.defenderForward.Evaluate(t), Throw.defenderHeight.Evaluate(t));

                if (frame >= Throw.releaseFrame)
                {
                    Released = true;
                    Fighter.Motor.Kinematic = false;
                    Target.ReceiveThrow(Fighter, Throw, facing, IsCounter);
                    if (Machine.Current != this)
                        return; // бросок на прогиб открыл партер — дальше ведёт сессия
                }
            }

            if (frame + 1 >= Throw.TotalAttackerFrames)
                Machine.ChangeState(FighterStateId.Idle);
        }
    }
}
