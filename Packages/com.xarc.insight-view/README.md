# XARC Insight View

SDK-agnostic 3D Exploded View framework for Unity VR/MR experiences, with a guided 4-step Setup Wizard and Meta XR All-in-One SDK integration.

## Installation (Git UPM Package)

In a Unity `6000.0+` project, open **Window > Package Manager > + > Install package from git URL...** and enter:

```text
https://github.com/Xarcoffl/Insight-View-Framework.git?path=Packages/com.xarc.insight-view#main
```

### Prerequisites in a New Unity Project
1. **DOTween** (`DG.Tweening` / `DOTween.dll`) imported into the project.
2. **Meta XR All-in-One SDK** (`com.meta.xr.sdk.all`) installed via Package Manager (automatically activates the `Xarc.InsightView.MetaXR` and `Xarc.InsightView.MetaXR.Editor` assemblies).
3. **TextMeshPro Essential Resources** imported (**Window > TextMeshPro > Import TMP Essential Resources**, or via the one-click button inside Step 1 of the Setup Wizard).

## Quick Start
1. Import the package—the **Insight View Setup Wizard** opens automatically on first import (or reopen via **XARC > Insight View > Setup Wizard**).
2. **Project Setup:** Choose Scene Name, Mode (`VR`, `MR`, or `Both`), and VR Framework.
3. **Model Manager:** Assign your 3D model (FBX/Prefab) and click **Initialize Engine**.
4. **Customize Model:** Optionally edit part names, assign world-space **Display Names** (blank hides the label), and select each part's explosion direction (`Stay`, `Left`, `Right`, `Up`, `Down`, `Forward`, `Backward`).
5. **Experience & Gestures:** Set part spacing, DOTween easing, animation duration, and hand microgestures, then click **Create Scene**.
