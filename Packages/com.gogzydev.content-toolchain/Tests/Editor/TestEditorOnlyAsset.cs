using UnityEngine;

namespace ContentToolchain.Tests
{
    /// <summary>A ScriptableObject declared in an editor-only assembly, which content profiles must refuse.</summary>
    internal sealed class TestEditorOnlyAsset : ScriptableObject
    {
    }
}
