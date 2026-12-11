namespace Xarc.InsightView
{
    /// <summary>
    /// Project experience mode configured in the Insight View Setup Wizard.
    /// </summary>
    public enum ExperienceMode
    {
        VR = 0,
        MR = 1,
        Both = 2
    }

    /// <summary>
    /// Active runtime mode when <see cref="ExperienceMode.Both"/> allows toggling.
    /// </summary>
    public enum ActiveXRMode
    {
        VR = 0,
        MR = 1
    }

    /// <summary>
    /// Abstracts switching between VR and MR passthrough rendering for a specific XR SDK.
    /// </summary>
    public interface IXRModeAdapter
    {
        void ApplyMode(ActiveXRMode mode);
    }
}
