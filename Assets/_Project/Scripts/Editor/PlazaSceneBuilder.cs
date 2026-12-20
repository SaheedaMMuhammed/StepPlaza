using System.Collections.Generic;
using System.Linq;
using StepPlaza.Bootstrap;
using StepPlaza.Core;
using StepPlaza.Networking;
using StepPlaza.Presentation;
using StepPlaza.Presentation.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace StepPlaza.EditorTools
{
    // Generates the Plaza scene, player prefab, materials and settings.
    // Menu: StepPlaza > Build Plaza Scene
    public static class PlazaSceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/Plaza.unity";
        private const string PrefabPath = Root + "/Prefabs/PlayerAvatar.prefab";
        private const string CoinPrefabPath = Root + "/Prefabs/Coin.prefab";
        private const string NetworkPrefabsPath = Root + "/Config/NetworkPrefabs.asset";
        private const string ConfigPath = Root + "/Config/GameConfig.asset";
        private const string PanelSettingsPath = Root + "/UI/HudPanelSettings.asset";
        private const string HudPath = Root + "/UI/Hud.uxml";
        private const string ThemePath = Root + "/UI/StepPlazaTheme.tss";
        private const string VolumeProfilePath = Root + "/Config/PlazaVolume.asset";
        private const string SkyboxPath = Root + "/Materials/Sky.mat";
        private const string ModelsPath = Root + "/Art/StepPlazaModels.fbx";
        private const string ParticleMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
        private const string LitShader = "Universal Render Pipeline/Lit";
        private const float ArenaHalfSize = 22f;

        // greyed out in play mode: running it there half-rebuilds the assets and breaks the scene
        [MenuItem("StepPlaza/Build Plaza Scene", true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("StepPlaza/Build Plaza Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[StepPlaza] Stop play mode before building the Plaza scene.");
                return;
            }

            EnsureFolders();
            LoadModels();
            var config = LoadOrCreate<GameConfig>(ConfigPath);
            var materials = new Materials();
            var prefab = BuildPlayerPrefab(config, materials);
            var coinPrefab = BuildCoinPrefab(materials);
            var networkPrefabs = BuildNetworkPrefabsList(coinPrefab);
            var panelSettings = BuildPanelSettings();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLighting();
            BuildPostProcessing();
            BuildEnvironment(materials);
            var camera = BuildCamera();
            var network = BuildNetworkManager(prefab, networkPrefabs);
            var registry = BuildRegistry();
            var (channel, coins) = BuildWorld(config, coinPrefab);
            var effects = BuildEffects(materials);
            var (document, nameplates) = BuildUi(panelSettings);
            BuildBootstrap(network, registry, channel, coins, effects, config, document, camera, nameplates);

            EditorSceneManager.SaveScene(scene, ScenePath);

            // reopen so the in-scene NetworkObjects get their ids from the saved scene, then save again
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var networkObject in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
            {
                EditorUtility.SetDirty(networkObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            ApplyPlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[StepPlaza] Plaza scene built at " + ScenePath);
        }

        private static void EnsureFolders()
        {
            foreach (var folder in new[] { "Config", "Materials", "Prefabs", "Scenes", "UI" })
            {
                if (!AssetDatabase.IsValidFolder($"{Root}/{folder}"))
                {
                    AssetDatabase.CreateFolder(Root, folder);
                }
            }
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private sealed class Materials
        {
            public readonly Material Ground = Make("Ground", new Color(0.47f, 0.72f, 0.40f));
            public readonly Material Path = Make("Path", new Color(0.93f, 0.86f, 0.72f));
            public readonly Material Plaza = Make("Plaza", new Color(0.86f, 0.83f, 0.78f));
            public readonly Material PlazaRing = Make("PlazaRing", new Color(0.72f, 0.66f, 0.60f));
            public readonly Material Wall = Make("Wall", new Color(0.95f, 0.91f, 0.84f));
            public readonly Material Wood = Make("Wood", new Color(0.55f, 0.36f, 0.22f));
            public readonly Material Leaves = Make("Leaves", new Color(0.30f, 0.62f, 0.33f));
            public readonly Material Bush = Make("Bush", new Color(0.24f, 0.52f, 0.30f));
            public readonly Material Soil = Make("Soil", new Color(0.40f, 0.28f, 0.20f));
            public readonly Material FlowerPink = Make("FlowerPink", new Color(0.98f, 0.52f, 0.70f));
            public readonly Material FlowerYellow = Make("FlowerYellow", new Color(1f, 0.85f, 0.30f));
            public readonly Material FlowerPurple = Make("FlowerPurple", new Color(0.66f, 0.50f, 0.95f));
            public readonly Material Metal = Make("LampMetal", new Color(0.22f, 0.24f, 0.28f));
            public readonly Material LampGlow = MakeEmissive("LampGlow", new Color(1f, 0.93f, 0.75f), new Color(1.6f, 1.3f, 0.8f));
            public readonly Material Water = MakeEmissive("Water", new Color(0.35f, 0.72f, 0.98f), new Color(0.05f, 0.18f, 0.30f));
            public readonly Material Stone = Make("Stone", new Color(0.74f, 0.75f, 0.79f));
            public readonly Material Avatar = Make("Avatar", Color.white);
            public readonly Material Dark = Make("AvatarFace", new Color(0.12f, 0.12f, 0.16f));
            public readonly Material Eyes = MakeGlossy("AvatarEyes", new Color(0.08f, 0.08f, 0.11f));
            public readonly Material Gold = MakeGold();
            public readonly Material Sparkle = MakeSparkle();

            private static Material MakeGold()
            {
                var material = MakeEmissive("Coin", new Color(1f, 0.78f, 0.15f), new Color(0.9f, 0.55f, 0.05f));
                material.SetFloat("_Metallic", 0.6f);
                material.SetFloat("_Smoothness", 0.75f);
                return material;
            }

            private static Material MakeGlossy(string name, Color color)
            {
                var material = Make(name, color);
                material.SetFloat("_Smoothness", 0.9f);
                return material;
            }

            private static Material MakeEmissive(string name, Color color, Color emission)
            {
                var material = Make(name, color);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                material.SetColor("_EmissionColor", emission);
                return material;
            }

            // default URP particle but additive, otherwise you can't see it on the light ground
            private static Material MakeSparkle()
            {
                // copy once and then reuse it, so the material keeps its id and old references still work
                var path = $"{Root}/Materials/Glow.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
                {
                    AssetDatabase.CopyAsset(ParticleMaterialPath, path);
                }

                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                material.SetFloat("_Blend", 2f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                material.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(material);
                return material;
            }

            private static Material Make(string name, Color color)
            {
                var path = $"{Root}/Materials/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find(LitShader));
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", 0.2f);
                EditorUtility.SetDirty(material);
                return material;
            }
        }

        private static GameObject BuildPlayerPrefab(GameConfig config, Materials materials)
        {
            var root = new GameObject("PlayerAvatar");
            root.AddComponent<NetworkObject>();

            var controller = root.AddComponent<CharacterController>();
            controller.center = new Vector3(0f, 1f, 0f);
            controller.height = 2f;
            controller.radius = 0.45f;

            var networkTransform = root.AddComponent<NetworkTransform>();
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            networkTransform.Interpolate = true;
            networkTransform.SyncRotAngleX = false;
            networkTransform.SyncRotAngleZ = false;
            networkTransform.SyncScaleX = false;
            networkTransform.SyncScaleY = false;
            networkTransform.SyncScaleZ = false;

            var motor = root.AddComponent<PlayerMotor>();
            var activity = root.AddComponent<PlayerActivity>();
            var avatar = root.AddComponent<PlayerAvatar>();
            var view = root.AddComponent<AvatarView>();

            // body parts that bob/lean go under "Visual", feet are animated separately
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var body = Model("AvatarBody", visual, Vector3.zero, materials.Avatar);
            Model("AvatarEyes", visual, Vector3.zero, materials.Eyes, castShadows: false);
            var leftFoot = Model("AvatarFoot", root.transform, new Vector3(-0.2f, 0f, 0f), materials.Dark);
            var rightFoot = Model("AvatarFoot", root.transform, new Vector3(0.2f, 0f, 0f), materials.Dark);
            leftFoot.name = "FootL";
            rightFoot.name = "FootR";

            SetReferences(motor, ("config", config), ("controller", controller));
            SetReferences(activity, ("config", config));
            SetReferences(avatar, ("motor", motor), ("activity", activity));
            SetReferences(view, ("avatar", avatar), ("config", config), ("visual", visual), ("leftFoot", leftFoot.transform), ("rightFoot", rightFoot.transform));
            SetArray(view, "tintedRenderers", body.GetComponent<Renderer>());

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            ClearInScenePlaced(prefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static NetworkObject BuildCoinPrefab(Materials materials)
        {
            var root = new GameObject("Coin");
            var networkObject = root.AddComponent<NetworkObject>();
            var view = root.AddComponent<CoinView>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Model("Coin", visual, Vector3.zero, materials.Gold, castShadows: false);

            SetReferences(view, ("visual", visual));

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CoinPrefabPath);
            ClearInScenePlaced(prefab);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<NetworkObject>();
        }

        // The prefab roots are built inside the Plaza scene, so Netcode marks them "in-scene placed"
        // before they're saved. On a prefab that's wrong: every spawned copy would warn
        // "Dynamically spawning InScenePlaced network object".
        private static void ClearInScenePlaced(GameObject prefab)
        {
            var serialized = new SerializedObject(prefab.GetComponent<NetworkObject>());
            serialized.FindProperty("m_InScenePlaced").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        private static NetworkPrefabsList BuildNetworkPrefabsList(NetworkObject coinPrefab)
        {
            var list = LoadOrCreate<NetworkPrefabsList>(NetworkPrefabsPath);
            var serialized = new SerializedObject(list);
            serialized.FindProperty("List").ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            list.Add(new NetworkPrefab { Prefab = coinPrefab.gameObject });
            EditorUtility.SetDirty(list);
            return list;
        }

        private static PanelSettings BuildPanelSettings()
        {
            var settings = LoadOrCreate<PanelSettings>(PanelSettingsPath);
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1600, 900);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static void BuildLighting()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.color = new Color(1f, 0.93f, 0.80f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            light.transform.rotation = Quaternion.Euler(42f, -40f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.76f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.70f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.28f);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, SkyboxPath);
            }

            sky.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.95f));
            sky.SetColor("_GroundColor", new Color(0.55f, 0.62f, 0.55f));
            sky.SetFloat("_AtmosphereThickness", 0.8f);
            sky.SetFloat("_Exposure", 1.2f);
            sky.SetFloat("_SunSize", 0.03f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = light;

            // fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.87f, 0.95f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 110f;
        }

        private static void BuildPostProcessing()
        {
            AssetDatabase.DeleteAsset(VolumeProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.6f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.15f);
            color.contrast.Override(12f);
            color.saturation.Override(18f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);

            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static void BuildEnvironment(Materials m)
        {
            var world = new GameObject("Environment").transform;
            var size = ArenaHalfSize * 2f;

            Primitive(PrimitiveType.Cube, "Ground", world, new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size), m.Ground, keepCollider: true);
            Primitive(PrimitiveType.Cube, "PathNS", world, new Vector3(0f, 0.01f, 0f), new Vector3(4f, 0.02f, size), m.Path, keepCollider: false);
            Primitive(PrimitiveType.Cube, "PathEW", world, new Vector3(0f, 0.01f, 0f), new Vector3(size, 0.02f, 4f), m.Path, keepCollider: false);

            // floor + darker border
            Primitive(PrimitiveType.Cylinder, "PlazaRing", world, new Vector3(0f, 0.012f, 0f), new Vector3(27f, 0.012f, 27f), m.PlazaRing, keepCollider: false);
            Primitive(PrimitiveType.Cylinder, "PlazaFloor", world, new Vector3(0f, 0.02f, 0f), new Vector3(25.6f, 0.012f, 25.6f), m.Plaza, keepCollider: false);

            // walls
            const float wallHeight = 1.2f;
            var half = ArenaHalfSize;
            Primitive(PrimitiveType.Cube, "WallN", world, new Vector3(0f, wallHeight / 2f, half), new Vector3(size, wallHeight, 1f), m.Wall, true);
            Primitive(PrimitiveType.Cube, "WallS", world, new Vector3(0f, wallHeight / 2f, -half), new Vector3(size, wallHeight, 1f), m.Wall, true);
            Primitive(PrimitiveType.Cube, "WallE", world, new Vector3(half, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, size), m.Wall, true);
            Primitive(PrimitiveType.Cube, "WallW", world, new Vector3(-half, wallHeight / 2f, 0f), new Vector3(1f, wallHeight, size), m.Wall, true);

            // fountain in the middle
            var fountain = new GameObject("Fountain").transform;
            fountain.SetParent(world);
            var stone = Model("FountainStone", fountain, Vector3.zero, m.Stone);
            stone.AddComponent<MeshCollider>().sharedMesh = stone.GetComponent<MeshFilter>().sharedMesh;
            Model("FountainWater", fountain, Vector3.zero, m.Water, castShadows: false);
            FountainSpray(fountain, new Vector3(0f, 2.6f, 0f), m.Sparkle);

            // trees + benches
            var props = new GameObject("Props").transform;
            props.SetParent(world);
            foreach (var corner in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                var c = corner * 12f;
                Tree(props, new Vector3(c.x, 0f, c.y), m, pine: false);
                Tree(props, new Vector3(c.x + 4f * corner.x, 0f, c.y - 3f * corner.y), m, pine: true);
                Tree(props, new Vector3(c.x + 5f * corner.x, 0f, c.y + 4.5f * corner.y), m, pine: true);
                Bench(props, new Vector3(c.x - 4f * corner.x, 0f, c.y), corner.x > 0 ? 90f : -90f, m);
                FlowerBed(props, new Vector3(c.x * 0.62f + 3f * corner.x, 0f, c.y * 0.62f - 3.5f * corner.y), m);
            }

            // lamps
            for (var i = 0; i < 8; i++)
            {
                var angle = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Lamp(props, new Vector3(Mathf.Cos(angle) * 13.6f, 0f, Mathf.Sin(angle) * 13.6f), m);
            }

            // hedges, leave gaps for the paths
            var hedgeRandom = new System.Random(7);
            for (var x = -19f; x <= 19f; x += 2.4f)
            {
                if (Mathf.Abs(x) < 3.5f)
                {
                    continue;
                }

                Hedge(props, new Vector3(x, 0f, half - 1.4f), hedgeRandom, m);
                Hedge(props, new Vector3(x, 0f, -half + 1.4f), hedgeRandom, m);
                Hedge(props, new Vector3(half - 1.4f, 0f, x), hedgeRandom, m);
                Hedge(props, new Vector3(-half + 1.4f, 0f, x), hedgeRandom, m);
            }
        }

        private static void Lamp(Transform parent, Vector3 position, Materials m)
        {
            var lamp = Group("Lamp", parent, position, 0f);
            Model("LampPost", lamp, Vector3.zero, m.Metal);
            Model("LampGlobe", lamp, Vector3.zero, m.LampGlow, castShadows: false);
            var collider = lamp.gameObject.AddComponent<CapsuleCollider>();
            collider.radius = 0.15f;
            collider.height = 3.2f;
            collider.center = new Vector3(0f, 1.6f, 0f);
        }

        private static void FlowerBed(Transform parent, Vector3 position, Materials m)
        {
            var bed = Group("FlowerBed", parent, position, 0f);
            Model("PlanterStone", bed, Vector3.zero, m.Stone);
            Model("PlanterSoil", bed, Vector3.zero, m.Soil);

            var colors = new[] { m.FlowerPink, m.FlowerYellow, m.FlowerPurple };
            var random = new System.Random((int)(position.x * 31f + position.z * 17f));
            for (var i = 0; i < 16; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var radius = Mathf.Sqrt((float)random.NextDouble()) * 1.1f;
                var offset = new Vector3(Mathf.Cos(angle) * radius, 0.2f, Mathf.Sin(angle) * radius);
                var flower = Group("Flower", bed, position + offset, (float)random.NextDouble() * 360f);
                flower.localScale = Vector3.one * (0.9f + (float)random.NextDouble() * 0.5f);
                Model("FlowerStem", flower, Vector3.zero, m.Leaves, castShadows: false);
                Model("FlowerPetals", flower, Vector3.zero, colors[i % colors.Length], castShadows: false);
            }
        }

        private static void Hedge(Transform parent, Vector3 position, System.Random random, Materials m)
        {
            var hedge = Group("Hedge", parent, position, (float)random.NextDouble() * 360f);
            hedge.localScale = Vector3.one * (0.9f + (float)random.NextDouble() * 0.35f);
            Model("Bush", hedge, Vector3.zero, m.Bush);
        }

        private static void FountainSpray(Transform parent, Vector3 position, Material material)
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
            var particles = go.AddComponent<ParticleSystem>();

            var main = particles.main;
            main.startLifetime = 1.1f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.75f, 1f, 0.55f), new Color(0.8f, 0.9f, 1f, 0.45f));

            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            main.gravityModifier = 1f;
            main.maxParticles = 300;

            var emission = particles.emission;
            emission.rateOverTime = 90f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.1f;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        }

        private static void Tree(Transform parent, Vector3 position, Materials m, bool pine)
        {
            var random = new System.Random((int)(position.x * 13f + position.z * 7f));
            var tree = Group(pine ? "Pine" : "Tree", parent, position, (float)random.NextDouble() * 360f);
            tree.localScale = Vector3.one * (0.9f + (float)random.NextDouble() * 0.3f);
            Model("TreeTrunk", tree, Vector3.zero, m.Wood);
            Model(pine ? "PineCanopy" : "TreeCanopy", tree, Vector3.zero, pine ? m.Bush : m.Leaves);

            var collider = tree.gameObject.AddComponent<CapsuleCollider>();
            collider.radius = 0.3f;
            collider.height = 3f;
            collider.center = new Vector3(0f, 1.5f, 0f);
        }

        private static void Bench(Transform parent, Vector3 position, float yaw, Materials m)
        {
            var bench = Group("Bench", parent, position, yaw);
            Model("BenchWood", bench, Vector3.zero, m.Wood);
            Model("BenchMetal", bench, Vector3.zero, m.Metal);
            var collider = bench.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(2.3f, 0.55f, 0.75f);
            collider.center = new Vector3(0f, 0.27f, -0.05f);
        }

        private static Camera BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 50f;
            var cameraData = go.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(new Vector3(0f, 34f, -30f), Quaternion.Euler(48f, 0f, 0f));
            go.AddComponent<CameraFollow>();
            return camera;
        }

        private static NetworkManager BuildNetworkManager(GameObject playerPrefab, NetworkPrefabsList prefabs)
        {
            var go = new GameObject("NetworkManager");
            var network = go.AddComponent<NetworkManager>();
            var transport = go.AddComponent<UnityTransport>();
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 4;
            // default is 30s, too slow to notice a crashed client
            transport.DisconnectTimeoutMS = 10000;

            network.NetworkConfig ??= new NetworkConfig();
            network.NetworkConfig.NetworkTransport = transport;
            network.NetworkConfig.PlayerPrefab = playerPrefab;
            network.NetworkConfig.ConnectionApproval = true;
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabs);
            EditorUtility.SetDirty(network);
            return network;
        }

        private static PlayerRegistry BuildRegistry()
        {
            var go = new GameObject("PlayerRegistry");
            go.AddComponent<NetworkObject>();
            return go.AddComponent<PlayerRegistry>();
        }

        private static (WorldChannel, CoinField) BuildWorld(GameConfig config, NetworkObject coinPrefab)
        {
            var go = new GameObject("World");
            go.AddComponent<NetworkObject>();
            var channel = go.AddComponent<WorldChannel>();
            var coins = go.AddComponent<CoinField>();
            SetReferences(coins, ("config", config), ("coinPrefab", coinPrefab));
            return (channel, coins);
        }

        private static FeedbackEffects BuildEffects(Materials materials)
        {
            var go = new GameObject("FeedbackEffects");
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var effects = go.AddComponent<FeedbackEffects>();
            SetReferences(effects, ("audioSource", source), ("sparkleMaterial", materials.Sparkle));
            return effects;
        }

        private static (UIDocument, NameplateLayer) BuildUi(PanelSettings panelSettings)
        {
            var go = new GameObject("UI");
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudPath);
            var nameplates = go.AddComponent<NameplateLayer>();

            // without this the Game view doesn't pass typed text to the menu's text fields
            // (Input System only project). The HUD buttons are not focusable, so arrow / WASD
            // navigation can't press them by accident.
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            return (document, nameplates);
        }

        private static void BuildBootstrap(NetworkManager network, PlayerRegistry registry, WorldChannel channel, CoinField coins, FeedbackEffects effects,
            GameConfig config, UIDocument document, Camera camera, NameplateLayer nameplates)
        {
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            SetReferences(bootstrap,
                ("network", network),
                ("registry", registry),
                ("channel", channel),
                ("coins", coins),
                ("effects", effects),
                ("config", config),
                ("document", document),
                ("worldCamera", camera),
                ("cameraFollow", camera.GetComponent<CameraFollow>()),
                ("nameplates", nameplates));
        }

        private static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = "Step Plaza";
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
        }

        private static Dictionary<string, Mesh> _meshes;

        // meshes from the FBX made by Tools/Blender/build_models.py
        private static void LoadModels()
        {
            if (AssetImporter.GetAtPath(ModelsPath) is not ModelImporter importer)
            {
                throw new System.InvalidOperationException($"[StepPlaza] {ModelsPath} is missing. Run Tools/Blender/build_models.py first.");
            }

            if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.SaveAndReimport();
            }

            _meshes = AssetDatabase.LoadAllAssetsAtPath(ModelsPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
        }

        private static Transform Group(string name, Transform parent, Vector3 position, float yaw)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return group;
        }

        private static GameObject Model(string mesh, Transform parent, Vector3 localPosition, Material material, bool castShadows = true)
        {
            if (!_meshes.TryGetValue(mesh, out var sharedMesh))
            {
                throw new KeyNotFoundException($"[StepPlaza] Model '{mesh}' is not in {ModelsPath}.");
            }

            var go = new GameObject(mesh);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }

            return go;
        }

        private static void SetReferences(Object target, params (string field, Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach (var (field, value) in references)
            {
                var property = serialized.FindProperty(field);
                if (property == null)
                {
                    Debug.LogError($"[StepPlaza] {target.GetType().Name} has no serialized field '{field}'.");
                    continue;
                }

                property.objectReferenceValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, params Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
