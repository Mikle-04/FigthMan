using System;
using PutMastera.Controls;
using PutMastera.Data;
using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Какие клипы играет боец в каждом состоянии. Пустое поле — запасной клип (обычно стойка).
    /// Клипы — Humanoid, поэтому подходят любому бойцу на стандартном скелете (свои из Blender и Mixamo).
    /// </summary>
    [CreateAssetMenu(fileName = "AnimationSet", menuName = "Путь мастера/Animation Set")]
    public sealed class FighterAnimationSet : ScriptableObject
    {
        [Serializable]
        public struct MoveAnimation
        {
            public MoveData move;
            public AnimationClip clip;
            [Tooltip("Где в клипе начинается попадание (0..1). Сюда ложится конец замаха (startupFrames).")]
            [Range(0f, 1f)] public float impactStart;
            [Tooltip("Где в клипе кончается попадание (0..1). Сюда ложится конец активных кадров.")]
            [Range(0f, 1f)] public float impactEnd;
        }

        [Header("Стойки и передвижение (петли)")]
        public AnimationClip idle;
        public AnimationClip walkForward;
        public AnimationClip walkBackward;
        public AnimationClip crouch;

        [Header("Действия (растягиваются на длительность состояния)")]
        public AnimationClip jump;
        public AnimationClip dash;
        public AnimationClip dodgeBack;
        public AnimationClip dodgeForward;

        [Header("Защита")]
        [Tooltip("Поза блока стоя (держится последний кадр).")]
        public AnimationClip block;
        public AnimationClip crouchBlock;
        public AnimationClip blockHit;
        public AnimationClip parry;

        [Header("Реакции")]
        public AnimationClip hitHigh;
        public AnimationClip hitLow;
        public AnimationClip stagger;
        public AnimationClip guardBroken;
        public AnimationClip defeated;

        [Header("Захваты и падения (этап 8; клипы растягиваются на кадры броска — оба бойца синхронны)")]
        public AnimationClip grab;
        [Tooltip("Бросающий: бросок вперёд.")]
        public AnimationClip throwForward;
        [Tooltip("Бросающий: бросок за спину.")]
        public AnimationClip throwBack;
        [Tooltip("Брошенный: от захвата до отпускания.")]
        public AnimationClip thrown;
        [Tooltip("Лежит после броска (уже на земле — петля или держится последний кадр).")]
        public AnimationClip knockdown;
        [Tooltip("Сбит подсечкой: падение из стойки и лежание.")]
        public AnimationClip sweptDown;
        public AnimationClip getUp;

        [Header("Удары")]
        public MoveAnimation[] moves;
        [Tooltip("Если у приёма нет своего клипа: удары рукой.")]
        public MoveAnimation genericPunch;
        [Tooltip("Если у приёма нет своего клипа: удары ногой.")]
        public MoveAnimation genericKick;

        public bool TryGetMove(MoveData move, out MoveAnimation animation)
        {
            if (moves != null)
            {
                foreach (var entry in moves)
                {
                    if (entry.move == move && entry.clip != null)
                    {
                        animation = entry;
                        return true;
                    }
                }
            }

            animation = move != null && move.button == FighterButtons.Kick ? genericKick : genericPunch;
            return animation.clip != null;
        }
    }
}
