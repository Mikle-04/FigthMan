namespace PutMastera.Controls
{
    /// <summary>
    /// Кто управляет бойцом: игрок, ИИ, повтор записи. Боец не знает, кто именно.
    /// Реализуется компонентом на том же GameObject, что и Fighter.
    /// </summary>
    public interface IFighterInputSource
    {
        /// <summary>Вызывается ровно один раз за кадр симуляции.</summary>
        FighterInputFrame Sample();
    }
}
