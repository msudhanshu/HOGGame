using Nixin.Game.Core;
using NUnit.Framework;

namespace Game.Unity.EditTests
{
    /// <summary>The project's DebugConfig asset may have flags on (unlock all); tests run with everything off.</summary>
    [SetUpFixture]
    public sealed class DebugConfigIsolation
    {
        [OneTimeSetUp]
        public void Isolate() => DebugConfig.SetOverride(DebugConfig.CreateForTests());

        [OneTimeTearDown]
        public void Restore() => DebugConfig.SetOverride(null);
    }
}
