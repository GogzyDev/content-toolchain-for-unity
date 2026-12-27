# Getting started

## Install

Content Toolchain needs Unity 6.6 (6000.6) or newer. Install it one of these ways:

- **OpenUPM:** run `openupm add com.gogzydev.content-toolchain` in the project folder, or add the OpenUPM registry
  under **Project Settings > Package Manager** with the scope `com.gogzydev` and install **Content Toolchain** from
  **My Registries**.
- **Git URL:** in **Window > Package Manager**, choose **+ > Install package from git URL** and enter
  `https://github.com/GogzyDev/content-toolchain-for-unity.git#upm`. Add a version to pin it, for example `#0.1.0`.

The **Getting Started** sample (**Package Manager > Content Toolchain > Samples**) is a small game over a base content
directory and a DLC. Its README walks through everything on this page with ready-made content.

## 1. Make a content type

Content roots are ScriptableObjects. Any runtime ScriptableObject type works:

```csharp
using UnityEngine;

[CreateAssetMenu(menuName = "My Game/Zone")]
public sealed class ZoneDefinition : ScriptableObject
{
    public string DisplayName;
    public Unity.Loading.LoadableSceneId Scene;
}
```

Create a few assets of it in a folder, for example `Assets/Content/Zones`.

## 2. Create a content profile

Open **File > Content Profiles** and click **New**. The profile is created in `Assets/Settings/Content Profiles` (see
[Settings](settings.md)). In its inspector:

1. Under **Content Types**, add `ZoneDefinition` and leave it as **Root**.
2. Under **Rules**, the new profile has an **Everywhere** rule, which takes every asset of its types in the project.
   Replace it with a **Folders** rule on `Assets/Content` if you prefer.
3. The status line at the top runs the checks and counts what would be built, and **Preview** lists each asset with
   the rule that found it.

Click **Build**. The directory is written to `Builds/Content/<Platform>/<Name>`, and the build report opens.

## 3. Load it

```csharp
using ContentToolchain;
using UnityEngine;

public sealed class ZoneList : MonoBehaviour
{
    private ContentLoader<ZoneDefinition> m_Zones;

    private async void Start()
    {
        await ContentDirectories.WaitUntilReadyAsync();
        m_Zones = new ContentLoader<ZoneDefinition>();
        foreach (ZoneDefinition zone in m_Zones.Roots)
        {
            Debug.Log(zone.DisplayName);
        }
    }

    private void OnDestroy()
    {
        m_Zones?.Dispose();
    }
}
```

Enter Play mode: the zones are listed straight from the project, without a build. To test the built directory
instead, choose **Built Content** in the main toolbar's **Content** dropdown (see [Play mode](play-mode.md)).

## 4. Ship it with a player

1. Open **File > Build Profiles**, select your player's build profile, and choose **Add Settings > Content**.
2. Set your content profile to **Build and Include**.
3. Build the player as usual. The content is built first and ships in the player's StreamingAssets, and the player
   registers it before the first scene loads.

Next: [Content profiles](content-profiles.md) covers rules and settings, and [Loading content](loading.md) covers
loaders, references and scenes.
