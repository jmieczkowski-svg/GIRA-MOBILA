using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameArtSetup
{
    private const string ArtRoot = "Assets/Art";
    private const string FrameRoot = "Assets/Art/GeneratedFrames";
    private const string AnimationRoot = "Assets/Art/GeneratedFrames/Animations";
    private const string ControllerRoot = "Assets/Art/GeneratedFrames/Controllers";
    private const string EnvironmentPrefabRoot = "Assets/Art/Prefabs/Environment";

    [MenuItem("GIRA MOBILA/Setup offline infinite map")]
    public static void SetupInfiniteWorld()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != "Assets/Scenes/SampleScene.unity")
        {
            Debug.LogError("Open SampleScene before setting up the offline infinite map.");
            return;
        }

        GameObject manager = GameObject.Find("GameManager");
        GameObject ground = GameObject.Find("Ground");
        GameObject staticDecorations = GameObject.Find("EnvironmentDecorations");
        if (manager == null || ground == null || staticDecorations == null)
        {
            Debug.LogError("Required scene objects are missing: GameManager, Ground or EnvironmentDecorations.");
            return;
        }

        InfiniteWorldStreamer streamer = manager.GetComponent<InfiniteWorldStreamer>();
        if (streamer == null) streamer = Undo.AddComponent<InfiniteWorldStreamer>(manager);

        SerializedObject serializedStreamer = new SerializedObject(streamer);
        serializedStreamer.FindProperty("groundTemplate").objectReferenceValue = ground.GetComponent<SpriteRenderer>();
        serializedStreamer.FindProperty("staticEnvironmentRoot").objectReferenceValue = staticDecorations;
        serializedStreamer.FindProperty("chunkSize").vector2Value = new Vector2(20f, 11f);
        serializedStreamer.FindProperty("chunkRadius").intValue = 1;
        serializedStreamer.FindProperty("minimumPropsPerChunk").intValue = 2;
        serializedStreamer.FindProperty("maximumPropsPerChunk").intValue = 4;
        serializedStreamer.FindProperty("playerSafeRadius").floatValue = 3f;

        string[] prefabPaths = Directory.GetFiles(EnvironmentPrefabRoot, "*.prefab");
        System.Array.Sort(prefabPaths, System.StringComparer.OrdinalIgnoreCase);
        SerializedProperty prefabs = serializedStreamer.FindProperty("environmentPrefabs");
        prefabs.arraySize = prefabPaths.Length;
        for (int i = 0; i < prefabPaths.Length; i++)
        {
            string assetPath = prefabPaths[i].Replace('\\', '/');
            prefabs.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }

        serializedStreamer.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Offline infinite map configured with pooled 20x11 chunks and deterministic environment props.");
    }

    [MenuItem("GIRA MOBILA/Prepare pixel art")]
    public static void Build()
    {
        Directory.CreateDirectory(AnimationRoot);
        Directory.CreateDirectory(ControllerRoot);
        Directory.CreateDirectory(EnvironmentPrefabRoot);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureSpriteImports();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        AnimationClip eyeClip = CreateSequenceClip("EyeMele", "Enemies/EyeMele", 10, true);
        AnimationClip shootingEyeClip = CreateSequenceClip("ShootingEye", "Enemies/ShootingEye", 10, true);
        AnimationClip mushroomClip = CreateSequenceClip("MushroomMele", "Enemies/MushroomMele", 10, true);
        AnimationClip campfireClip = CreateSequenceClip("Ognisko_1", "Environment/Ognisko_1", 10, true);
        AnimationClip attackDownClip = CreateSequenceClip("PlayerAttackDown", "Characters/Player/Sword_atack_down", 10, false);
        AnimationClip attackUpClip = CreateSequenceClip("PlayerAttackUp", "Characters/Player/Sword_atack_up", 10, false);

        AnimatorController eyeController = CreateLoopController("Eye", eyeClip);
        AnimatorController shootingEyeController = CreateLoopController("ShootingEye", shootingEyeClip);
        AnimatorController campfireController = CreateLoopController("Campfire", campfireClip);
        AnimatorController playerController = CreatePlayerController(attackUpClip, attackDownClip);

        Sprite playerIdle = LoadFrame("Characters/Player/Sword_atack_down", 0);
        AttachToPrefab("Assets/Prefabs/Player.prefab", playerIdle, playerController);
        AttachToPrefab("Assets/Prefabs/Eye.prefab", LoadFrame("Enemies/EyeMele", 0), eyeController);
        AttachToPrefab("Assets/Prefabs/ShootingEye.prefab", LoadFrame("Enemies/ShootingEye", 0), shootingEyeController);
        CreateEnvironmentPrefabs(campfireController);
        DecorateCurrentScene();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("GIRA MOBILA art setup completed. Player, Eye and ShootingEye visuals now use pixel sprites and animation clips.");
    }

    private static void ConfigureSpriteImports()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".gif", System.StringComparison.OrdinalIgnoreCase))
                continue;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = path.Contains("/Characters/Player/") ? 64f : 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }

    private static AnimationClip CreateSequenceClip(string clipName, string folder, int fps, bool loop)
    {
        string frameDirectory = FrameRoot + "/" + folder;
        string[] files = Directory.GetFiles(frameDirectory, "frame_*.png");
        System.Array.Sort(files, System.StringComparer.OrdinalIgnoreCase);
        if (files.Length == 0)
            throw new System.IO.FileNotFoundException("No extracted animation frames found in " + frameDirectory);

        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[files.Length + 1];
        Sprite lastSprite = null;
        for (int i = 0; i < files.Length; i++)
        {
            string assetPath = files[i].Replace('\\', '/');
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
                throw new System.InvalidOperationException("Unity did not import an animation frame as a Sprite: " + assetPath);
            keys[i] = new ObjectReferenceKeyframe { time = i / (float)fps, value = sprite };
            lastSprite = sprite;
        }
        keys[files.Length] = new ObjectReferenceKeyframe { time = files.Length / (float)fps, value = lastSprite };

        string clipPath = AnimationRoot + "/" + clipName + ".anim";
        DeleteGeneratedAsset(clipPath);
        AnimationClip clip = new AnimationClip { name = clipName, frameRate = fps };
        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, clipPath);
        return clip;
    }

    private static AnimatorController CreateLoopController(string controllerName, AnimationClip clip)
    {
        string path = ControllerRoot + "/" + controllerName + ".controller";
        DeleteGeneratedAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState initial = machine.defaultState;
        if (initial == null)
        {
            initial = machine.AddState("Loop");
            machine.defaultState = initial;
        }
        initial.name = "Loop";
        initial.motion = clip;
        return controller;
    }

    private static AnimatorController CreatePlayerController(AnimationClip attackUp, AnimationClip attackDown)
    {
        string path = ControllerRoot + "/Player.controller";
        DeleteGeneratedAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("AttackUp", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("AttackDown", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.defaultState;
        if (idle == null)
        {
            idle = machine.AddState("Idle");
            machine.defaultState = idle;
        }
        idle.name = "Idle";
        idle.motion = CreateIdleClip(LoadFrame("Characters/Player/Sword_atack_down", 0));
        AnimatorState up = machine.AddState("Attack Up");
        up.motion = attackUp;
        AnimatorState down = machine.AddState("Attack Down");
        down.motion = attackDown;

        AnimatorStateTransition idleToUp = idle.AddTransition(up);
        idleToUp.hasExitTime = false;
        idleToUp.duration = 0f;
        idleToUp.AddCondition(AnimatorConditionMode.If, 0f, "AttackUp");
        AnimatorStateTransition idleToDown = idle.AddTransition(down);
        idleToDown.hasExitTime = false;
        idleToDown.duration = 0f;
        idleToDown.AddCondition(AnimatorConditionMode.If, 0f, "AttackDown");

        AddReturnTransition(up, idle);
        AddReturnTransition(down, idle);
        return controller;
    }

    private static AnimationClip CreateIdleClip(Sprite sprite)
    {
        string path = AnimationRoot + "/PlayerIdle.anim";
        DeleteGeneratedAsset(path);
        AnimationClip clip = new AnimationClip { name = "PlayerIdle", frameRate = 10f };
        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, new[]
        {
            new ObjectReferenceKeyframe { time = 0f, value = sprite },
            new ObjectReferenceKeyframe { time = .1f, value = sprite }
        });
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static void AddReturnTransition(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = 0f;
    }

    private static Sprite LoadFrame(string folder, int frame)
    {
        string path = FrameRoot + "/" + folder + "/frame_" + frame.ToString("D2") + ".png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            throw new System.InvalidOperationException("Missing pixel-art sprite frame: " + path);
        return sprite;
    }

    private static void AttachToPrefab(string prefabPath, Sprite sprite, RuntimeAnimatorController controller)
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            SpriteRenderer renderer = prefab.GetComponent<SpriteRenderer>();
            if (renderer == null)
                throw new System.InvalidOperationException("Prefab has no SpriteRenderer: " + prefabPath);
            renderer.sprite = sprite;
            renderer.color = Color.white;
            Animator animator = prefab.GetComponent<Animator>();
            if (animator == null)
                animator = prefab.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    private static void CreateEnvironmentPrefabs(AnimatorController campfireController)
    {
        string[] files = Directory.GetFiles(ArtRoot + "/Environment", "*.png");
        System.Array.Sort(files, System.StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            string assetPath = file.Replace('\\', '/');
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
                continue;
            string prefabPath = EnvironmentPrefabRoot + "/" + Path.GetFileNameWithoutExtension(file) + ".prefab";
            DeleteGeneratedAsset(prefabPath);
            GameObject prop = new GameObject(Path.GetFileNameWithoutExtension(file));
            SpriteRenderer renderer = prop.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 0;
            PrefabUtility.SaveAsPrefabAsset(prop, prefabPath);
            Object.DestroyImmediate(prop);
        }

        Sprite campfireSprite = LoadFrame("Environment/Ognisko_1", 0);
        string campfirePath = EnvironmentPrefabRoot + "/Campfire.prefab";
        DeleteGeneratedAsset(campfirePath);
        GameObject campfire = new GameObject("Campfire");
        SpriteRenderer campfireRenderer = campfire.AddComponent<SpriteRenderer>();
        campfireRenderer.sprite = campfireSprite;
        campfireRenderer.sortingOrder = 0;
        campfire.AddComponent<Animator>().runtimeAnimatorController = campfireController;
        PrefabUtility.SaveAsPrefabAsset(campfire, campfirePath);
        Object.DestroyImmediate(campfire);
    }

    private static void DecorateCurrentScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != "Assets/Scenes/SampleScene.unity")
            return;

        GameObject oldRoot = GameObject.Find("EnvironmentDecorations");
        if (oldRoot != null)
            Object.DestroyImmediate(oldRoot);

        GameObject root = new GameObject("EnvironmentDecorations");
        Undo.RegisterCreatedObjectUndo(root, "Create environment decorations");
        string[,] placements =
        {
            { "Enviro_Tree_v1", "-8.7", "3.7" },
            { "Enviro_Tree_v1", "8.7", "3.7" },
            { "fence_stone_1", "0", "4.9" },
            { "Grave_1", "-5.6", "3.8" },
            { "Grave_2", "-2.8", "3.8" },
            { "Grave_3", "2.8", "3.8" },
            { "Grave_4", "5.6", "3.8" },
            { "Plant_1", "-8.8", "-3.8" },
            { "Plant_3", "8.7", "-3.6" },
            { "Stone_1", "-7.3", "-0.8" },
            { "Stone_3", "7.2", "0.6" },
            { "Stone_4", "-5.2", "-3.9" },
            { "mushroom_1", "4.8", "-3.8" },
            { "Campfire", "0", "-3.7" }
        };

        for (int i = 0; i < placements.GetLength(0); i++)
        {
            string prefabPath = EnvironmentPrefabRoot + "/" + placements[i, 0] + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                continue;

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (instance == null)
                continue;
            instance.name = placements[i, 0];
            instance.transform.SetParent(root.transform, true);
            instance.transform.position = new Vector3(float.Parse(placements[i, 1], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(placements[i, 2], System.Globalization.CultureInfo.InvariantCulture), 0f);
            SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();
            if (renderer != null)
                renderer.sortingOrder = 0;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void DeleteGeneratedAsset(string path)
    {
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            AssetDatabase.DeleteAsset(path);
    }
}
