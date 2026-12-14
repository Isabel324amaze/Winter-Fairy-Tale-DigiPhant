// Winter Fairy Tale - import settings for the rigged coal boss model (Little Coal, BlenderModels/XiaoMeiQiu/rig_coalball.py).
// Generic rig, file scale (the FBX is exported with FBX_SCALE_ALL: 1 unit = 1 m, about 2 m tall), axis conversion
// baked, and the Blender takes "Armature|Sit" ... renamed to Sit / Idle / Walk (all loop; the FBX itself faces -Z)
// The coal boss builder (WFT_Builder_Boss_Coal.cs) uses it as the friendly form and replaces the imported materials.
using System;
using UnityEditor;

namespace WinterFairyTale.EditorTools
{
    class WFT_ModelImport_XiaoMeiQiu : AssetPostprocessor
    {
        public const string ModelPath = "Assets/WinterFairyTale/ExternalModels/XiaoMeiQiu.fbx";
        static readonly string[] Loops = { "Sit", "Idle", "Walk" };

        void OnPreprocessModel()
        {
            if (assetPath != ModelPath) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.useFileScale = true; mi.globalScale = 1f; mi.bakeAxisConversion = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // keeps the slot names the builder maps
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            mi.isReadable = false;
        }

        void OnPreprocessAnimation()
        {
            if (assetPath != ModelPath) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                int bar = c.takeName.LastIndexOf('|');
                c.name = bar >= 0 ? c.takeName.Substring(bar + 1) : c.takeName;
                c.loopTime = Array.IndexOf(Loops, c.name) >= 0;
                c.loopPose = false;
            }
            mi.clipAnimations = clips;
        }
    }
}
