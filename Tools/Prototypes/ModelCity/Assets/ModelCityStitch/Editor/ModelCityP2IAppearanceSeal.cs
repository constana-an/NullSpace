using System;
using UnityEditor;
using UnityEngine;

// Keep the released render recipe independent of whether the developer had
// previewed generated materials before inserting them into the build.
public static class ModelCityP2IAppearanceSeal
{
    static readonly string[] ReflectedOnly={
        "Assets/ModelCityBeyond/Court baked warm court lime courses.mat",
        "Assets/ModelCityBeyond/Court calm green drawer faces.mat",
        "Assets/ModelCityBeyond/Court continuous fleck across gray hearthstone.mat",
        "Assets/ModelCityBeyond/Court cool blue reflected plaster not black.mat",
        "Assets/ModelCityBeyond/Court edge of daylight on chalky limestone.mat",
        "Assets/ModelCityBeyond/Court faded tracing on large side drafting table.mat",
        "Assets/ModelCityBeyond/Court interior dark long timber bands.mat",
        "Assets/ModelCityBeyond/Court iron oxide eucalyptus steel.mat",
        "Assets/ModelCityBeyond/Court old sand-colored masonry court jamb.mat",
        "Assets/ModelCityBeyond/Court warm limewash in mixed reflected daylight.mat",
        "Assets/ModelCityBeyond/Court warmed smoked oak frames.mat",
        "Assets/ModelCityBeyond/P2 Visible warm opal inside spun lamp.mat",
        "Assets/ModelCityBeyond/P2 distant clerestory light.mat",
        "Assets/ModelCityBeyond/P2 thick sunlit glass.mat",
        "Assets/ModelCityBeyond/Reveal room practical ivory glow.mat",
        "Assets/ModelCityQ056/SC Fixed frosted diffuser.mat",
        "Assets/ModelCityQ06/Lamp's warm frosted diffuser.mat",
        "Assets/ModelCityQ06/Seated endpoint opal.mat",
        "Assets/ModelCityQ07/Lightwell deep gray where rail meets floor.mat",
        "Assets/ModelCityQ07/Lightwell deep grey-green kept below eye line.mat",
        "Assets/ModelCityQ07/Lightwell gallery warm mineral with quiet variations.mat",
        "Assets/ModelCityQ07/Lightwell hand formed black metal not another gold band.mat",
        "Assets/ModelCityQ07/Lightwell low saturation workroom brass.mat",
        "Assets/ModelCityQ07/Lightwell matte workroom oak.mat",
        "Assets/ModelCityQ07/Lightwell return lime chalk catches sky blue.mat",
        "Assets/ModelCityQ07/Lightwell warm distant north stair returning in sunlight.mat",
        "Assets/ModelCityQ07/Lightwell warm lime directly below the only daylight aperture.mat",
        "Assets/ModelCityQ07/P2C bright opaline registration strip.mat",
        "Assets/ModelCityQ08/Fold atelier cooler wrong moving panel reference ink.mat",
        "Assets/ModelCityQ08/Fold atelier dark oiled drawer behind the hinge.mat",
        "Assets/ModelCityQ08/Fold atelier deep blue-gray iron in the plotter opening.mat",
        "Assets/ModelCityQ08/Fold atelier edge of the tape where real hands wear it.mat",
        "Assets/ModelCityQ08/Fold atelier ivory paper floor and original exposed shelf.mat",
        "Assets/ModelCityQ08/Fold atelier lower well absorbs light independent of the paper state.mat",
        "Assets/ModelCityQ08/Fold atelier oxide only on old red crease and reference portal.mat",
        "Assets/ModelCityQ08/Fold atelier printed actual red correct moving panel.mat",
        "Assets/ModelCityQ08/Fold atelier printed tick marks only on the existing ramp.mat",
        "Assets/ModelCityQ08/Fold atelier quiet compressed olive archive casing.mat",
        "Assets/ModelCityQ08/Fold atelier smoked ash carries the paper workbench.mat",
        "Assets/ModelCityQ08/Fold atelier tape is aged brushed pewter bronze rather than yellow paint.mat",
        "Assets/ModelCityQ08/Fold atelier warm card-stock cut edge.mat",
        "Assets/ModelCityQ08/Fold atelier warm gray card shell mineral.mat",
        "Assets/ModelCityQ09/R09 gallery blue green graphite in the workshop floor shadow.mat",
        "Assets/ModelCityQ09/R09 gallery cinnabar indexing mark, one physical registration datum.mat",
        "Assets/ModelCityQ09/R09 gallery condensed oak below tabletop.mat",
        "Assets/ModelCityQ09/R09 gallery dark anodised feed slot darker than the face.mat",
        "Assets/ModelCityQ09/R09 gallery exposed ash fibres at the bevel.mat",
        "Assets/ModelCityQ09/R09 gallery paper lamina carries into the full standing threshold.mat",
        "Assets/ModelCityQ09/R09 gallery quiet daylight onto little chalk sections.mat",
        "Assets/ModelCityQ09/R09 gallery same blue gray structural edge at all three views.mat",
        "Assets/ModelCityQ09/R09 gallery warm painted hardboard in the enclosed side.mat",
        "Assets/ModelCityQ09/R09 gallery warm stone paper section to the eye.mat",
    };

    public static void Apply()
    {
        try {
            foreach(var path in ReflectedOnly)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material) throw new Exception("Missing released material "+path);
                material.DisableKeyword("_EMISSION");
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Released P2I reflected-light material policy matched: "+ReflectedOnly.Length);
            EditorApplication.Exit(0);
        } catch(Exception e) {
            Debug.LogException(e);
            EditorApplication.Exit(78);
        }
    }
}
