using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Generated level scenes are build output and not in git, so every PlayMode run first regenerates them from the
    /// level JSON (in the Editor, before entering Play mode). Fixtures that load a level scene carry
    /// <c>[PrebuildSetup(typeof(GeneratedScenesSetup))]</c>; the runner calls it once per run.
    /// The generator lives in the editor-only assembly, which this test assembly cannot reference: call it by name.
    /// </summary>
    public class GeneratedScenesSetup : IPrebuildSetup
    {
        public void Setup()
        {
#if UNITY_EDITOR
            var generator = System.Type.GetType("NullSpace.EditorTools.LevelSceneGenerator, NullSpace.Editor", throwOnError: true);
            generator.GetMethod("GenerateAll", System.Type.EmptyTypes).Invoke(null, null); // GenerateAll(bool force) is an overload
#endif
        }
    }
}
