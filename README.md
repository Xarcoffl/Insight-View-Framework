# XARC Insight View Framework

Dedicated Unity `6000.3+` development project and UPM package host for **XARC Insight View** — an SDK-agnostic interactive 3D Exploded View framework for VR and MR.

## Install as a Git UPM Package

In any Unity `6000.0+` project, open **Window > Package Manager > + > Install package from git URL...** and enter:

```text
https://github.com/Xarcoffl/Insight-View-Framework.git?path=Packages/com.xarc.insight-view#main
```

Or add directly to `Packages/manifest.json`:

```json
"com.xarc.insight-view": "https://github.com/Xarcoffl/Insight-View-Framework.git?path=Packages/com.xarc.insight-view#main"
```

## Repository Structure

- `Packages/com.xarc.insight-view/` — The distributable UPM package (`Runtime/`, `Adapters/MetaXR/`, `Editor/`).
- `Assets/Plugins/Demigiant/DOTween/` — DOTween dependency used during framework development.

See [Packages/com.xarc.insight-view/README.md](Packages/com.xarc.insight-view/README.md) for package prerequisites and the 4-step Setup Wizard workflow.
