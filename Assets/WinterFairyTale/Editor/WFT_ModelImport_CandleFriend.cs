// Winter Fairy Tale - import settings for the rigged candle friend (candle companion, BlenderModels/CandleFriend/rig_candle.py).
// Generic rig, file scale (the FBX is exported with FBX_SCALE_ALL in real metres: about 1 m tall, used at scale 1),
// axis conversion baked, and the Blender takes "Armature|Sit" ... renamed to Sit / Idle / Walk (all loop; the FBX
// itself faces -Z). Two skinned meshes: CandleFriend_Mesh (wax, face, hands, feet) and CandleFriend_Flame.
// The candle boss builder (WFT_Builder_Boss_Candle.cs) uses it as the friendly form and replaces the imported materials.
using System;
using UnityEditor;

namespace WinterFairyTale.EditorTools
{
    class WFT_ModelImport_CandleFriend : AssetPostprocessor
    {
        public const string ModelPath = "Assets/WinterFairyTale/ExternalModels/CandleFriend.fbx";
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
            mi.isReadable = true;                                                     // the builder copies the flame mesh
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
