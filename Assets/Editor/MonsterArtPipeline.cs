#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightShiftLastCheckout.EditorTools
{
    /// <summary>Extracts the supplied contact-sheet frames and builds Unity clips/controller/prefab assets.</summary>
    [InitializeOnLoad]
    public static class MonsterArtPipeline
    {
        const string ResourceRoot = "Assets/Resources/NightShiftArt";
        const string FrameRoot = ResourceRoot + "/MonsterFrames";
        const string AnimationRoot = "Assets/Animations/Monster";
        const string ControllerPath = ResourceRoot + "/MonsterAnimator.controller";
        const string PrefabPath = "Assets/Prefabs/FireProjectile.prefab";
        const int CanvasSize = 192;
        const int PixelsPerUnit = 128;

        sealed class Frame
        {
            public string name;
            public int x, y, width, height;
            public Frame(string key, int left, int top, int w, int h) { name = key; x = left; y = top; width = w; height = h; }
        }

        static MonsterArtPipeline()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying && AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath) == null)
                    BuildAll();
            };
        }

        [MenuItem("Night Shift/Build Monster Art, Animations and Projectile Prefab")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(FrameRoot); Directory.CreateDirectory(AnimationRoot); Directory.CreateDirectory("Assets/Prefabs");
            ExtractAllFrames();
            ExtractHealthBars();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureFrameImports();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildAnimationClips();
            BuildAnimatorController();
            BuildFireProjectilePrefab();
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Night Shift monster art, animations, Animator Controller and fire projectile prefab generated from supplied artwork.");
        }

        static void ExtractAllFrames()
        {
            string zombiePath = "Assets/Art/Sprites/zombie.jpeg";
            string firePath = "Assets/Art/Sprites/zombie spitting fire.jpeg";
            ExtractSheet(zombiePath, ZombieFrames());
            ExtractSheet(firePath, FireFrames());
        }

        static void ExtractHealthBars()
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            string path = "Assets/Art/Sprites/health.jpeg";
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(path), false)) throw new InvalidOperationException("Could not load supplied health UI sheet.");
            SaveHealthCrop(source, 388, 530, 168, 58, ResourceRoot + "/health_bar_green.png");
            SaveHealthCrop(source, 922, 530, 168, 58, ResourceRoot + "/health_bar_empty.png");
            UnityEngine.Object.DestroyImmediate(source);
            ConfigureTexture(ResourceRoot + "/health_bar_green.png");
            ConfigureTexture(ResourceRoot + "/health_bar_empty.png");
        }

        static void SaveHealthCrop(Texture2D source, int left, int top, int width, int height, string outputPath)
        {
            int bottom = source.height - top - height;
            var cropped = source.GetPixels(left, bottom, width, height);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            texture.SetPixels(cropped); texture.Apply(false, false);
            File.WriteAllBytes(outputPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        static List<Frame> ZombieFrames()
        {
            var frames = new List<Frame>();
            AddRow(frames, "idle", new[] { 25, 185, 352, 512 }, 75, 152, 168);
            AddRow(frames, "walk_down", new[] { 25, 129, 233 }, 314, 104, 168);
            AddRow(frames, "walk_up", new[] { 352, 456, 560 }, 314, 104, 168);
            AddRow(frames, "walk_side", new[] { 679, 783, 887 }, 314, 104, 168);
            AddRow(frames, "walk_side_alt", new[] { 1007, 1111, 1215 }, 314, 104, 168);
            AddRow(frames, "attack_melee", new[] { 25, 185, 352, 512, 679, 839, 1007, 1167 }, 552, 152, 168);
            return frames;
        }

        static List<Frame> FireFrames()
        {
            var frames = new List<Frame>();
            AddRow(frames, "fire_windup", new[] { 25, 185, 352, 512, 679 }, 75, 152, 168);
            AddRow(frames, "fire_spit", new[] { 25, 244, 460, 679, 895, 1111 }, 314, 204, 168);
            AddRow(frames, "fire_side", new[] { 25, 185, 352, 512, 679 }, 552, 152, 168);
            AddRow(frames, "fire_recovery", new[] { 839, 959, 1079, 1199 }, 552, 120, 168);
            return frames;
        }

        static void AddRow(List<Frame> frames, string prefix, int[] xPositions, int y, int width, int height)
        {
            for (int i = 0; i < xPositions.Length; i++) frames.Add(new Frame(prefix + "_" + i.ToString("00"), xPositions[i], y, width, height));
        }

        static void ExtractSheet(string assetPath, List<Frame> frames)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes(assetPath), false)) throw new InvalidOperationException("Could not load supplied monster sheet: " + assetPath);
            var pixels = source.GetPixels32();
            foreach (var frame in frames)
            {
                int inset = 5, cropWidth = frame.width - inset * 2, cropHeight = frame.height - inset * 2;
                int left = frame.x + inset, top = frame.y + inset;
                int bottom = source.height - top - cropHeight;
                var crop = new Color32[cropWidth * cropHeight];
                for (int y = 0; y < cropHeight; y++)
                    Array.Copy(pixels, (bottom + y) * source.width + left, crop, y * cropWidth, cropWidth);
                RemoveConnectedSheetBackground(crop, cropWidth, cropHeight);

                var output = new Texture2D(CanvasSize, CanvasSize, TextureFormat.RGBA32, false, false);
                var canvas = new Color32[CanvasSize * CanvasSize];
                int offsetX = (CanvasSize - cropWidth) / 2, offsetY = 8;
                for (int y = 0; y < cropHeight && y + offsetY < CanvasSize; y++)
                    Array.Copy(crop, y * cropWidth, canvas, (y + offsetY) * CanvasSize + offsetX, cropWidth);
                output.SetPixels32(canvas); output.Apply(false, false);
                File.WriteAllBytes(FrameRoot + "/" + frame.name + ".png", output.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(output);
            }
            UnityEngine.Object.DestroyImmediate(source);
        }

        static void RemoveConnectedSheetBackground(Color32[] pixels, int width, int height)
        {
            // The supplied sheets are JPEGs on a flat blue-grey card. Flood-fill only that connected card color;
            // keeping the operation edge-connected preserves similar dark colors inside the monster outlines.
            Color32 key = Average(pixels[0], pixels[width - 1], pixels[(height - 1) * width], pixels[height * width - 1]);
            var seen = new bool[pixels.Length]; var queue = new int[pixels.Length]; int read = 0, write = 0;
            void Seed(int index) { if (!seen[index] && Near(pixels[index], key)) { seen[index] = true; queue[write++] = index; } }
            for (int x = 0; x < width; x++) { Seed(x); Seed((height - 1) * width + x); }
            for (int y = 0; y < height; y++) { Seed(y * width); Seed(y * width + width - 1); }
            while (read < write)
            {
                int index = queue[read++]; var c = pixels[index]; c.a = 0; pixels[index] = c;
                int x = index % width, y = index / width;
                if (x > 0) Seed(index - 1); if (x + 1 < width) Seed(index + 1);
                if (y > 0) Seed(index - width); if (y + 1 < height) Seed(index + width);
            }
        }

        static Color32 Average(Color32 a, Color32 b, Color32 c, Color32 d) => new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
        static bool Near(Color32 a, Color32 b) => Mathf.Abs(a.r - b.r) <= 22 && Mathf.Abs(a.g - b.g) <= 22 && Mathf.Abs(a.b - b.b) <= 22;

        static void ConfigureFrameImports()
        {
            foreach (string file in Directory.GetFiles(FrameRoot, "*.png"))
            {
                string assetPath = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (!importer) continue;
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom; settings.spritePivot = new Vector2(.5f, .08f);
                importer.SetTextureSettings(settings); importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true; importer.SaveAndReimport();
            }
        }

        static void ConfigureTexture(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (!importer) return;
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.SaveAndReimport();
        }

        static void BuildAnimationClips()
        {
            BuildClip("Idle", LoadFrames("idle", 4), 7f, true);
            BuildClip("PatrolDown", LoadFrames("walk_down", 3), 7f, true);
            BuildClip("PatrolUp", LoadFrames("walk_up", 3), 7f, true);
            BuildClip("PatrolSide", LoadFrames("walk_side", 3), 7f, true);
            BuildClip("PatrolSideAlt", LoadFrames("walk_side_alt", 3), 7f, true);
            BuildClip("ChaseDown", LoadFrames("walk_down", 3), 13f, true);
            BuildClip("ChaseUp", LoadFrames("walk_up", 3), 13f, true);
            BuildClip("ChaseSide", LoadFrames("walk_side", 3), 13f, true);
            BuildClip("Search", LoadFrames("idle", 4), 4f, true);
            BuildClip("ClawAttack", LoadFrames("attack_melee", 8), 9f, false);
            BuildFireAttack("FireAttackFront", "fire_windup", 5, "fire_spit", 6, "fire_recovery", 4, 8f, 5f / 8f);
            BuildFireAttack("FireAttackSide", "fire_side", 5, "fire_recovery", 4, null, 0, 8f, 2f / 8f);
            BuildClip("Stare", new[] { LoadExistingSprite("Assets/Resources/NightShiftArt/monster_eye.png") }, 1f, true);
            var transformFrames = new List<Sprite> { LoadExistingSprite("Assets/Resources/NightShiftArt/cashier.png") };
            transformFrames.AddRange(LoadFrames("idle", 4));
            BuildClip("Transform", transformFrames.ToArray(), 5f, false, "AnimationTransformationComplete", .78f);
        }

        static Sprite[] LoadFrames(string prefix, int count)
        {
            var sprites = new Sprite[count];
            for (int i = 0; i < count; i++) sprites[i] = LoadExistingSprite(FrameRoot + "/" + prefix + "_" + i.ToString("00") + ".png");
            return sprites;
        }

        static Sprite LoadExistingSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite) throw new InvalidOperationException("Expected sprite was not imported: " + path);
            return sprite;
        }

        static void BuildFireAttack(string name, string firstPrefix, int firstCount, string secondPrefix, int secondCount,
            string thirdPrefix, int thirdCount, float fps, float fireEventTime)
        {
            var frames = new List<Sprite>();
            frames.AddRange(LoadFrames(firstPrefix, firstCount));
            frames.AddRange(LoadFrames(secondPrefix, secondCount));
            if (!string.IsNullOrEmpty(thirdPrefix)) frames.AddRange(LoadFrames(thirdPrefix, thirdCount));
            BuildClip(name, frames.ToArray(), fps, false, "AnimationFireRelease", fireEventTime,
                "AnimationAttackComplete", (frames.Count - 1.25f) / fps);
        }

        static AnimationClip BuildClip(string name, Sprite[] frames, float fps, bool loop, string firstEvent = null,
            float firstEventTime = 0f, string secondEvent = null, float secondEventTime = 0f)
        {
            var clip = new AnimationClip { name = name, frameRate = fps };
            var binding = EditorCurveBinding.PPtrCurve("Cashier Visual", typeof(SpriteRenderer), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            var events = new List<AnimationEvent>();
            if (!string.IsNullOrEmpty(firstEvent)) events.Add(new AnimationEvent { time = firstEventTime, functionName = firstEvent });
            if (!string.IsNullOrEmpty(secondEvent)) events.Add(new AnimationEvent { time = secondEventTime, functionName = secondEvent });
            if (events.Count > 0) AnimationUtility.SetAnimationEvents(clip, events.ToArray());
            string path = AnimationRoot + "/" + name + ".anim";
            var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (old) { EditorUtility.CopySerialized(clip, old); UnityEngine.Object.DestroyImmediate(clip); return old; }
            AssetDatabase.CreateAsset(clip, path); return clip;
        }

        static void BuildAnimatorController()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing) AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Motion", AnimatorControllerParameterType.Int);
            controller.AddParameter("Facing", AnimatorControllerParameterType.Int);
            controller.AddParameter("FireAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Transform", AnimatorControllerParameterType.Trigger);
            var layer = controller.layers[0]; var machine = layer.stateMachine;

            AddState(machine, "PatrolDown", "PatrolDown", true);
            AddState(machine, "PatrolUp", "PatrolUp", false); AddState(machine, "PatrolSide", "PatrolSide", false);
            AddState(machine, "DetectStare", "Stare", false);
            AddState(machine, "ChaseDown", "ChaseDown", false); AddState(machine, "ChaseUp", "ChaseUp", false); AddState(machine, "ChaseSide", "ChaseSide", false);
            AddState(machine, "Search", "Search", false);
            AddState(machine, "FireAttackFront", "FireAttackFront", false);
            AddState(machine, "FireAttackSide", "FireAttackSide", false);
            AddState(machine, "Transform", "Transform", false);
            AddState(machine, "ClawAttack", "ClawAttack", false);

            AddMotionTransitions(machine, "PatrolDown", 0, 0); AddMotionTransitions(machine, "PatrolDown", 5, 0);
            AddMotionTransitions(machine, "PatrolUp", 0, 1); AddMotionTransitions(machine, "PatrolUp", 5, 1);
            AddMotionTransitions(machine, "PatrolSide", 0, 2); AddMotionTransitions(machine, "PatrolSide", 5, 2);
            AddSingleConditionTransition(machine, "DetectStare", "Motion", AnimatorConditionMode.Equals, 1);
            AddMotionTransitions(machine, "ChaseDown", 2, 0); AddMotionTransitions(machine, "ChaseUp", 2, 1); AddMotionTransitions(machine, "ChaseSide", 2, 2);
            AddMotionTransitions(machine, "Search", 3, 0); AddMotionTransitions(machine, "Search", 3, 1); AddMotionTransitions(machine, "Search", 3, 2);
            AddAttackTransition(machine, "FireAttackFront", 0); AddAttackTransition(machine, "FireAttackFront", 1); AddAttackTransition(machine, "FireAttackSide", 2);
            AddSingleConditionTransition(machine, "Transform", "Transform", AnimatorConditionMode.If, 0);
            return;
        }

        static AnimatorState AddState(AnimatorStateMachine machine, string stateName, string clipName, bool isDefault)
        {
            var state = machine.AddState(stateName);
            state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "/" + clipName + ".anim");
            if (isDefault) machine.defaultState = state;
            return state;
        }

        static AnimatorState FindState(AnimatorStateMachine machine, string name)
        { foreach (var child in machine.states) if (child.state.name == name) return child.state; return null; }

        static void AddMotionTransitions(AnimatorStateMachine machine, string stateName, int motion, int facing)
        {
            var transition = machine.AddAnyStateTransition(FindState(machine, stateName));
            transition.hasExitTime = false; transition.duration = 0f; transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.Equals, motion, "Motion");
            transition.AddCondition(AnimatorConditionMode.Equals, facing, "Facing");
        }

        static void AddSingleConditionTransition(AnimatorStateMachine machine, string stateName, string parameter,
            AnimatorConditionMode mode, float value)
        {
            var transition = machine.AddAnyStateTransition(FindState(machine, stateName));
            transition.hasExitTime = false; transition.duration = 0f; transition.canTransitionToSelf = false;
            transition.AddCondition(mode, value, parameter);
        }

        static void AddAttackTransition(AnimatorStateMachine machine, string stateName, int facing)
        {
            var transition = machine.AddAnyStateTransition(FindState(machine, stateName));
            transition.hasExitTime = false; transition.duration = 0f; transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0, "FireAttack");
            transition.AddCondition(AnimatorConditionMode.Equals, facing, "Facing");
        }

        static void BuildFireProjectilePrefab()
        {
            var go = new GameObject("Fire Projectile");
            var body = go.AddComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic; body.gravityScale = 0; body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var hitBox = go.AddComponent<CircleCollider2D>(); hitBox.radius = .22f; hitBox.isTrigger = true;
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main; main.loop = true; main.startLifetime = .28f; main.startSpeed = .25f; main.startSize = .4f;
            main.startColor = new Color(1f, .27f, .035f, .95f); main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = system.emission; emission.rateOverTime = 42f;
            var shape = system.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .12f;
            var psRenderer = go.GetComponent<ParticleSystemRenderer>(); psRenderer.sortingOrder = 25;
            var light = go.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Point; light.color = new Color(1f, .22f, .035f); light.intensity = .75f; light.pointLightOuterRadius = 1.25f;
            var projectile = go.AddComponent<FireProjectile>(); projectile.damage = 20; projectile.speed = 5f; projectile.lifetime = 3f;
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
