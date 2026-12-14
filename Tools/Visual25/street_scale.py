"""r2. The street activates a second URP asset before the first street camera."""
from pathlib import Path
import sys
root=Path(sys.argv[1]).resolve()
assert root==Path(__file__).resolve().parents[2]/'Builds/Visual25/StudyProject'
assert not (root/'.git').exists() and not (root/'Temp/UnityLockfile').exists()
scripts=root/'Assets/_Project/Scripts'
probe=scripts/'Rendering/ScaleProbe25.cs'
street=scripts/'Playtests/ParadoxLookdevPipeline.cs'
assert not probe.is_symlink() and not street.is_symlink()
a=probe.read_text()
b=street.read_text()
def patch(src,old,new):
    assert src.count(old)==1,old
    return src.replace(old,new)
a=patch(a,'        int oldW,oldH,oldOutW,oldOutH;', '''        int oldW,oldH,oldOutW,oldOutH,oldScene;
        internal static void ApplyScale25(RenderPipelineAsset source)
        {
            if (Application.isEditor || !Arg("-v25Scale")) return;
            if (source is UniversalRenderPipelineAsset asset) asset.renderScale=.85f;
        }''')
a=patch(a,'''            if (Arg("-v25Scale") && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                asset.renderScale=.85f;''','            ApplyScale25(GraphicsSettings.currentRenderPipeline);')
a=patch(a,'            if (oldW==d.width', '''            var scene=info.camera.gameObject.scene;
            if (oldScene==scene.handle && oldW==d.width''')
a=patch(a,'            oldW=d.width;', '            oldScene=scene.handle;oldW=d.width;')
a=patch(a,' api={SystemInfo.graphicsDeviceType}', ' api={SystemInfo.graphicsDeviceType} scene={scene.name}')
b=patch(b,'                QualitySettings.renderPipeline = pipeline;', '''                NullSpace.Rendering.ScaleProbe25.ApplyScale25(pipeline);
                QualitySettings.renderPipeline = pipeline;''')
probe.write_text(a)
street.write_text(b)
