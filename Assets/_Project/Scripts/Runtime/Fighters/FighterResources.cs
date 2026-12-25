using System;
using UnityEngine;

namespace PutMastera.Fighters
{
    /// <summary>Здоровье и выносливость бойца. Обычный C#-класс: легко тестировать без сцены.</summary>
    public sealed class FighterResources
    {
        public float MaxHealth { get; }
        public float MaxStamina { get; }
        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public bool IsDefeated => Health <= 0f;

        /// <summary>Вызывается при любом изменении здоровья или выносливости (для интерфейса).</summary>
        public event Action<FighterResources> Changed;

        private int framesSinceStaminaSpent = int.MaxValue;

        public FighterResources(float maxHealth, float maxStamina)
        {
            MaxHealth = maxHealth;
            MaxStamina = maxStamina;
            Health = maxHealth;
            Stamina = maxStamina;
        }

        /// <summary>Наносит урон. Возвращает true, если этот урон победил бойца.</summary>
        public bool ApplyDamage(float amount)
        {
            if (amount <= 0f || IsDefeated)
                return false;

            Health = Mathf.Max(0f, Health - amount);
            Changed?.Invoke(this);
            return IsDefeated;
        }

        /// <summary>Тратит выносливость, если её хватает. Иначе ничего не меняет и возвращает false.</summary>
        public bool TrySpendStamina(float cost)
        {
            if (cost <= 0f)
                return true;
            if (Stamina < cost)
                return false;

            Stamina -= cost;
            framesSinceStaminaSpent = 0;
            Changed?.Invoke(this);
            return true;
        }

        /// <summary>Вызывается раз в кадр симуляции. Восстанавливает выносливость после паузы delayFrames.</summary>
        public void TickStaminaRegen(float amountPerFrame, int delayFrames)
        {
            if (framesSinceStaminaSpent < int.MaxValue)
                framesSinceStaminaSpent++;

            if (framesSinceStaminaSpent <= delayFrames || Stamina >= MaxStamina)
                return;

            Stamina = Mathf.Min(MaxStamina, Stamina + amountPerFrame);
            Changed?.Invoke(this);
        }
    }
}
