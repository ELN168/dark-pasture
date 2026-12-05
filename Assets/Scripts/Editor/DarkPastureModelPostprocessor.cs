#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Configures Humanoid / Generic / Static FBX import settings and clip looping rules
    /// deterministically for all art assets under Assets/Art/ during headless CI and Editor imports.
    /// </summary>
    public sealed class DarkPastureModelPostprocessor : AssetPostprocessor
    {
        private static readonly string[] HumanoidModelNames =
        {
            "RogueHooded",
            "Zombie",
            "Skeleton_Rogue",
            "Skeleton_Warrior",
            "UAL1_Standard",
            "UAL2_Standard"
        };

        private static readonly string[] GenericModelNames =
        {
            "Spider",
            "Rat"
        };

        private void OnPreprocessModel()
        {
            if (!IsArtFbxAsset())
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            if (MatchesAny(fileName, HumanoidModelNames))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            else if (MatchesAny(fileName, GenericModelNames))
            {
                importer.animationType = ModelImporterAnimationType.Generic;
            }
            else
            {
                importer.animationType = ModelImporterAnimationType.None;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsArtFbxAsset())
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null)
            {
                return;
            }

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips == null || clips.Length == 0)
            {
                return;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].loopTime = ShouldLoopClip(clips[i].name);
            }

            importer.clipAnimations = clips;
        }

        private bool IsArtFbxAsset()
        {
            return assetPath.StartsWith("Assets/Art/", StringComparison.OrdinalIgnoreCase)
                && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesAny(string value, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (string.Equals(value, candidates[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ShouldLoopClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return false;
            }

            string lower = clipName.ToLowerInvariant();
            if (lower.Contains("pose")
                || lower.Contains("attack")
                || lower.Contains("shoot")
                || lower.Contains("death")
                || lower.Contains("hit")
                || lower.Contains("jump_start")
                || lower.Contains("jump_land")
                || lower.Contains("roll")
                || lower.Contains("dodge")
                || lower.Contains("scratch")
                || lower.Contains("bite")
                || lower.Contains("taunt")
                || lower.Contains("use_item"))
            {
                return false;
            }

            return lower.Contains("idle")
                || lower.Contains("walk")
                || lower.Contains("run")
                || lower.Contains("jog")
                || lower.Contains("sprint")
                || lower.Contains("loop")
                || lower.Contains("crawl");
        }
    }
}
#endif
