using UnityEngine;

namespace PutMastera.Animation
{
    /// <summary>
    /// Инерционные переходы между движениями (inertialization): новое движение сразу играет в полную силу,
    /// а разница с позой, в которой боец был на самом деле, плавно гасится до нуля за заданное число кадров
    /// (с учётом скорости, с которой кости двигались до переключения). В отличие от смешивания двух клипов:
    ///  — прерывание перехода (A → B → C) начинается из фактической позы, без скачка;
    ///  — удар не «разбавляется» стойкой: рука идёт по своей траектории с первого кадра.
    /// Работает после вычисления позы аниматором и до IK: читает локальные повороты костей Humanoid и положение таза,
    /// дописывает к ним затухающую поправку. Время — кадры боя (в hitstop поправка замирает вместе с позой).
    /// </summary>
    public sealed class PoseInertializer
    {
        private struct Curve
        {
            // x(t) = A t⁵ + B t⁴ + C t³ + a0/2 t² + v0 t + x0, x(T) = x'(T) = x''(T) = 0
            public float X0, V0, HalfA0, A, B, C, Duration;

            public static Curve Create(float x0, float v0, float duration)
            {
                var c = default(Curve);
                if (x0 < 1e-5f || duration <= 0f)
                    return c;
                v0 = Mathf.Min(v0, 0f); // поправка не должна сначала вырасти
                var t = duration;
                if (v0 < 0f)
                    t = Mathf.Min(t, -5f * x0 / v0); // иначе кривая проскочит ноль
                if (t < 1e-3f)
                    return c;
                var a0 = Mathf.Max(0f, (-8f * v0 * t - 20f * x0) / (t * t));
                float t2 = t * t, t3 = t2 * t;
                c.X0 = x0;
                c.V0 = v0;
                c.HalfA0 = a0 * 0.5f;
                c.A = -(a0 * t2 + 6f * v0 * t + 12f * x0) / (2f * t3 * t2);
                c.B = (3f * a0 * t2 + 16f * v0 * t + 30f * x0) / (2f * t3 * t);
                c.C = -(3f * a0 * t2 + 12f * v0 * t + 20f * x0) / (2f * t3);
                c.Duration = t;
                return c;
            }

            public float Evaluate(float time)
            {
                if (time >= Duration)
                    return 0f;
                float t2 = time * time, t3 = t2 * time;
                return Mathf.Max(0f, A * t3 * t2 + B * t3 * time + C * t3 + HalfA0 * t2 + V0 * time + X0);
            }
        }

        private readonly Transform[] bones;
        private readonly Transform hips;
        private readonly Quaternion[] target;
        private readonly Quaternion[] written;
        private Quaternion[] last;
        private Quaternion[] previous;
        private readonly Vector3[] axes;
        private readonly Curve[] curves;

        private Vector3 hipsTarget, hipsWritten, hipsLast, hipsPrevious, hipsDirection;
        private Curve hipsCurve;

        private float lastFrame, previousFrame, startFrame;
        private bool hasLast, hasPrevious, active;

        public PoseInertializer(Animator animator)
        {
            var list = new System.Collections.Generic.List<Transform>();
            for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
            {
                var t = animator.GetBoneTransform(bone);
                if (t != null)
                    list.Add(t);
            }

            bones = list.ToArray();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var n = bones.Length;
            target = new Quaternion[n];
            written = new Quaternion[n];
            last = new Quaternion[n];
            previous = new Quaternion[n];
            axes = new Vector3[n];
            curves = new Curve[n];
        }

        /// <summary>Забыть историю и поправки (включение, смена режима): следующий кадр — как есть.</summary>
        public void Reset()
        {
            hasLast = hasPrevious = active = false;
        }

        /// <summary>
        /// Вызывать каждый кадр отрисовки сразу после вычисления позы. switched — в этом кадре началось новое движение:
        /// разница с прошлой показанной позой становится поправкой и гаснет за blendFrames кадров боя.
        /// </summary>
        public void Apply(float renderFrame, bool switched, float blendFrames)
        {
            // 1. Что дал аниматор. Кость, которую он в этом кадре не записал (значение — то, что писали мы), держит прежнюю цель.
            for (var i = 0; i < bones.Length; i++)
            {
                var current = bones[i].localRotation;
                if (!hasLast || !Same(current, written[i]))
                    target[i] = current;
            }

            if (hips != null)
            {
                var current = hips.localPosition;
                if (!hasLast || current != hipsWritten)
                    hipsTarget = current;
            }

            // 2. Новое движение: поправка = прошлая показанная поза относительно новой цели.
            if (switched && hasLast && blendFrames > 0f)
            {
                var dt = hasPrevious ? lastFrame - previousFrame : 0f;
                for (var i = 0; i < bones.Length; i++)
                {
                    var inverse = Quaternion.Inverse(target[i]);
                    var offset = last[i] * inverse;
                    if (offset.w < 0f)
                        offset = new Quaternion(-offset.x, -offset.y, -offset.z, -offset.w); // кратчайшая дуга
                    var v = new Vector3(offset.x, offset.y, offset.z);
                    var sin = v.magnitude;
                    var angle = 2f * Mathf.Atan2(sin, offset.w);
                    if (sin < 1e-5f)
                    {
                        curves[i] = default;
                        continue;
                    }

                    var axis = v / sin;
                    var velocity = 0f;
                    if (dt > 1e-4f)
                    {
                        var before = previous[i] * inverse;
                        if (before.w < 0f)
                            before = new Quaternion(-before.x, -before.y, -before.z, -before.w);
                        var angleBefore = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(before.x, before.y, before.z), axis), before.w);
                        velocity = (angle - angleBefore) / dt;
                    }

                    axes[i] = axis;
                    curves[i] = Curve.Create(angle, velocity, blendFrames);
                }

                var shift = hipsLast - hipsTarget;
                var distance = shift.magnitude;
                if (distance > 1e-5f)
                {
                    hipsDirection = shift / distance;
                    var velocity = dt > 1e-4f ? (distance - Vector3.Dot(hipsPrevious - hipsTarget, hipsDirection)) / dt : 0f;
                    hipsCurve = Curve.Create(distance, velocity, blendFrames);
                }
                else
                {
                    hipsCurve = default;
                }

                startFrame = renderFrame;
                active = true;
            }

            // 3. Дописать затухающую поправку.
            var time = renderFrame - startFrame;
            var anyLeft = false;
            for (var i = 0; i < bones.Length; i++)
            {
                var result = target[i];
                if (active)
                {
                    var x = curves[i].Evaluate(time);
                    if (x > 1e-5f)
                    {
                        result = Quaternion.AngleAxis(x * Mathf.Rad2Deg, axes[i]) * result;
                        bones[i].localRotation = result;
                        anyLeft = true;
                    }
                }

                written[i] = result;
            }

            if (hips != null)
            {
                var result = hipsTarget;
                if (active)
                {
                    var x = hipsCurve.Evaluate(time);
                    if (x > 1e-6f)
                    {
                        result += hipsDirection * x;
                        hips.localPosition = result;
                        anyLeft = true;
                    }
                }

                hipsWritten = result;
            }

            active = active && anyLeft;

            // 4. История для скорости: два последних разных момента времени боя (в hitstop время стоит — обновляем только последний).
            if (hasLast && renderFrame > lastFrame + 1e-4f)
            {
                var swap = previous;
                previous = last;
                last = swap;
                hipsPrevious = hipsLast;
                previousFrame = lastFrame;
                hasPrevious = true;
            }
            else if (hasLast && renderFrame < lastFrame - 1e-4f)
            {
                hasPrevious = false; // время пошло назад (перезапуск) — скорость неизвестна
            }

            System.Array.Copy(written, last, written.Length);
            hipsLast = hipsWritten;
            lastFrame = renderFrame;
            hasLast = true;
        }

        private static bool Same(Quaternion a, Quaternion b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
    }
}
