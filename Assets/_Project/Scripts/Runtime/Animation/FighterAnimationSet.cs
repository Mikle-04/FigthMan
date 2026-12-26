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
            [Tooltip("Плавная анимация: где в клипе начинается само движение приёма (0..1) — ожидание в стойке до этого не играется. 0 — с начала.")]
            [Range(0f, 1f)] public float trimIn;
            [Tooltip("Плавная анимация: где ударная конечность трогается с места (0..1). 0 — не размечено.")]
            [Range(0f, 1f)] public float launch;
            [Tooltip("Плавная анимация: где боец вернулся в стойку (0..1) — покачивание после этого не играется. 0 — до конца клипа.")]
            [Range(0f, 1f)] public float trimOut;
            [Tooltip("Вариант по дистанции до соперника в начале удара, м: от. 0 — без ограничения.")]
            [Min(0f)] public float minDistance;
            [Tooltip("До. 0 — без ограничения.")]
            [Min(0f)] public float maxDistance;
            [Tooltip("Клип только для рук и корпуса: ноги остаются в стойке или приседе (удар из приседа).")]
            public bool upperBodyOnly;

            public bool FitsDistance(float distance) =>
                (minDistance <= 0f || distance >= minDistance) && (maxDistance <= 0f || distance <= maxDistance);
        }

        [Header("Стойки и передвижение (петли)")]
        public AnimationClip idle;
        public AnimationClip walkForward;
        public AnimationClip walkBackward;
        public AnimationClip crouch;
        [Tooltip("Верх тела поверх шага, приседа и рывка (например, хват посоха). Пусто — руки из клипа ног.")]
        public AnimationClip upperBodyStance;

        [Header("Действия (растягиваются на длительность состояния)")]
        public AnimationClip jump;
        public AnimationClip dash;
        [Tooltip("Рывок назад (отход). Пусто — как рывок вперёд.")]
        public AnimationClip dashBack;
        public AnimationClip dodgeBack;
        public AnimationClip dodgeForward;

        [Header("Защита")]
        [Tooltip("Поза блока стоя (держится последний кадр).")]
        public AnimationClip block;
        public AnimationClip crouchBlock;
        public AnimationClip blockHit;
        public AnimationClip parry;

        [Header("Реакции (по месту и силе попадания)")]
        [Tooltip("Удар в голову (высокий).")]
        public AnimationClip hitHigh;
        [Tooltip("Пропустил удар, сидя в приседе.")]
        public AnimationClip hitLow;
        [Tooltip("Удар в корпус.")]
        public AnimationClip hitBody;
        [Tooltip("Удар по ногам (зона ног). Пусто — реакция корпуса.")]
        public AnimationClip hitLegs;
        [Tooltip("Тяжёлый удар — сильнее отбрасывает.")]
        public AnimationClip hitHeavy;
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

        [Serializable]
        public struct ReactionMark
        {
            public AnimationClip clip;
            [Tooltip("Где в клипе реакции наибольшее отклонение (0..1).")]
            [Range(0f, 1f)] public float peak;
        }

        [Header("Плавная анимация: пик отклонения в клипах реакций (заполняет «Подключить анимации Mixamo»)")]
        public ReactionMark[] reactions;

        [Serializable]
        public struct ClipSpan
        {
            public AnimationClip clip;
            [Tooltip("Где в клипе начинается само движение (0..1).")]
            [Range(0f, 1f)] public float start;
            [Tooltip("Где движение закончилось (0..1).")]
            [Range(0f, 1f)] public float end;
        }

        [Header("Живая стойка")]
        [Tooltip("Сила слоя дыхания и переноса веса (LivingStance). Меньше — если клип стойки сам заметно покачивается.")]
        [Range(0f, 1.5f)] public float livingStance = 1f;

        [Header("Плавная анимация: где в клипе само движение (уклон, подъём) — ожидание до и после не играется")]
        public ClipSpan[] spans;

        /// <summary>Участок клипа с самим движением; false — не размечен (играется целиком).</summary>
        public bool TryGetSpan(AnimationClip clip, out float start, out float end)
        {
            start = 0f;
            end = 1f;
            if (spans == null || clip == null)
                return false;
            foreach (var span in spans)
            {
                if (span.clip != clip || span.end <= span.start)
                    continue;
                start = span.start;
                end = span.end;
                return true;
            }

            return false;
        }

        /// <summary>Пик отклонения в клипе реакции (доля клипа); 0 — не размечен (клип растягивается на всё оглушение).</summary>
        public float ReactionPeak(AnimationClip clip)
        {
            if (reactions != null && clip != null)
            {
                foreach (var mark in reactions)
                {
                    if (mark.clip == clip)
                        return mark.peak;
                }
            }

            return 0f;
        }

        public bool TryGetMove(MoveData move, out MoveAnimation animation) => TryGetMove(move, 0f, out animation);

        /// <summary>Клип приёма с учётом дистанции до соперника: первый подходящий вариант, иначе первый без ограничений.</summary>
        public bool TryGetMove(MoveData move, float distance, out MoveAnimation animation)
        {
            if (moves != null)
            {
                MoveAnimation? fallback = null;
                foreach (var entry in moves)
                {
                    if (entry.move != move || entry.clip == null)
                        continue;
                    if (entry.FitsDistance(distance))
                    {
                        animation = entry;
                        return true;
                    }
                    fallback ??= entry;
                }

                if (fallback.HasValue)
                {
                    animation = fallback.Value;
                    return true;
                }
            }

            animation = move != null && move.button == FighterButtons.Kick ? genericKick : genericPunch;
            return animation.clip != null;
        }
    }
}
