using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Smoke test that proves the PlayMode test assembly compiles against the runtime assembly and runs, in the editor
    /// and later in a player. Replace it with real tests once the runtime has behaviour to protect.
    /// </summary>
    internal sealed class RuntimeTests
    {
        [UnityTest]
        public IEnumerator PlayMode_AdvancesFrames()
        {
            int start = Time.frameCount;

            yield return null;

            Assert.That(Time.frameCount, Is.GreaterThan(start));
        }
    }
}
