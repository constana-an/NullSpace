using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Playtests
{
    [DefaultExecutionOrder(-100)]
    public sealed class ParadoxLookdevPipeline : MonoBehaviour
    {
        [SerializeField] RenderPipelineAsset pipeline;

        RenderPipelineAsset previous;
        bool ownsOverride;

        public void Configure(RenderPipelineAsset asset) => pipeline = asset;

        void OnEnable()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SetOverride(SceneManager.GetActiveScene() == gameObject.scene);
        }

        void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SetOverride(false);
        }

        void OnActiveSceneChanged(Scene oldScene, Scene newScene) => SetOverride(newScene == gameObject.scene);

        void SetOverride(bool apply)
        {
            if (apply && !ownsOverride && pipeline)
            {
                previous = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = pipeline;
                ownsOverride = true;
            }
            else if (!apply && ownsOverride)
            {
                if (QualitySettings.renderPipeline == pipeline)
                    QualitySettings.renderPipeline = previous;
                ownsOverride = false;
            }
        }
    }
}
