using System;

namespace Xarc.InsightView
{
    /// <summary>
    /// High-level commands dispatched by gesture or controller input providers.
    /// </summary>
    public enum ExplodeCommandAction
    {
        None = 0,
        Explode = 1,
        Implode = 2,
        RestoreBaseline = 3
    }

    /// <summary>
    /// Abstracts input/gesture sources for driving an <see cref="ExplodedObjectController"/>.
    /// </summary>
    public interface IExplodeInputProvider
    {
        event Action<ExplodeCommandAction> OnCommandTriggered;
    }
}
