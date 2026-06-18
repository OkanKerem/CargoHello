// ─────────────────────────────────────────────────────────────────────────────
//  DepotSceneBuilder.cs
//  Run from menu: CargoDepot ▸ Build Depot Scene
//  Clears the current scene and builds the full cargo depot prototype.
// ─────────────────────────────────────────────────────────────────────────────

#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class DepotSceneBuilder
{
    // ── Colours ──────────────────────────────────────────────────────────────
    private static readonly Color FloorColor   = new(0.55f, 0.50f, 0.42f);
    private static readonly Color WallColor    = new(0.88f, 0.85f, 0.78f);
    private static readonly Color ShelfColor   = new(0.50f, 0.38f, 0.22f);
    private static readonly Color CounterColor = new(0.72f, 0.68f, 0.60f);
    private static readonly Color DeskColor    = new(0.40f, 0.35f, 0.28f);
    private static readonly Color BreakColor   = new(0.55f, 0.72f, 0.55f);

    // ── Shared references (set during build) ─────────────────────────────────
    private static FirstPersonController s_player;
    private static MailSystem            s_mailSystem;
    private static CustomerManager       s_customerManager;
    private static ScoreManager          s_scoreManager;
    private static StressSystem          s_stressSystem;
    private static BalanceIndicator      s_balanceIndicator;
    private static PackageSpawner        s_packageSpawner;
    private static InboundDeliveryManager s_inboundDelivery;
    private static DeliveryTruckController s_deliveryTruck;
    private static DayManager            s_dayManager;
    private static ComputerUI            s_computerUI;
    private static ShelfLabelUI          s_shelfLabelUI;
    private static DayReportUI           s_dayReportUI;
    private static CrosshairUI           s_crosshairUI;
    private static BalanceUI             s_balanceUI;
    private static DayClockUI            s_dayClockUI;

    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("CargoDepot/Build Depot Scene")]
    public static void Build()
    {
        if (!EditorUtility.DisplayDialog("Build Depot Scene",
                "This will CLEAR the current scene and build the depot prototype.\n\nContinue?",
                "Build", "Cancel"))
            return;

        ClearScene();
        EnsureFolders();
        EnsureCargoCompanies();

        BuildEnvironment();
        BuildManagers();
        BuildPlayer();
        BuildFurniture();
        BuildUI();
        WireReferences();

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[DepotSceneBuilder] Scene built and saved. Press Play — deliveries arrive in 2 waves (9 AM and 1 PM). Wire your truck Animator on DeliveryTruck.");
    }

    // ─── Clear ───────────────────────────────────────────────────────────────

    private static void ClearScene()
    {
        // Remove everything except Directional Light and Global Volume
        var roots = UnityEngine.SceneManagement.SceneManager
            .GetActiveScene().GetRootGameObjects();

        foreach (var go in roots)
        {
            bool keep = go.name == "Directional Light" || go.name == "Global Volume";
            if (!keep) Object.DestroyImmediate(go);
        }
    }

    // ─── Folders ─────────────────────────────────────────────────────────────

    private static void EnsureFolders()
    {
        EnsureFolder("Assets/ScriptableObjects");
        EnsureFolder("Assets/ScriptableObjects/Companies");
        EnsureFolder("Assets/Prefabs");
        EnsurePackageLayer();
    }

    private static void EnsurePackageLayer()
    {
        var tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagManager.Length == 0) return;

        var so = new SerializedObject(tagManager[0]);
        var layers = so.FindProperty("layers");
        if (layers == null) return;

        for (int i = 8; i <= 31; i++)
        {
            var layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = "Package";
                so.ApplyModifiedProperties();
                Debug.Log("[DepotSceneBuilder] Added 'Package' layer.");
                return;
            }

            if (layer.stringValue == "Package")
                return;
        }
    }

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string child  = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    // ─── Cargo Company SOs ───────────────────────────────────────────────────

    private static CargoCompanySO s_fastEx;
    private static CargoCompanySO s_budgetCargo;
    private static CargoCompanySO s_fragilePost;

    private static void EnsureCargoCompanies()
    {
        s_fastEx      = EnsureCompany("FastEx",      new Color(1f, 0.4f, 0f),  0.65f, 0.08f, 0.12f, 0.70f);
        s_budgetCargo = EnsureCompany("BudgetCargo", new Color(0.3f, 0.6f, 1f), 1.20f, 0.30f, 0.10f, 1.20f);
        s_fragilePost = EnsureCompany("FragilePost", new Color(0.8f, 0.2f, 0.8f), 1.00f, 0.05f, 0.65f, 1.00f);
    }

    private static CargoCompanySO EnsureCompany(string name, Color color,
        float patience, float damaged, float fragile, float arrivalMult)
    {
        string path = $"Assets/ScriptableObjects/Companies/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<CargoCompanySO>(path);
        if (existing != null) return existing;

        // Logo textures are assigned manually on each company asset after import.
        var so = ScriptableObject.CreateInstance<CargoCompanySO>();
        so.companyName           = name;
        so.brandColor            = color;
        so.patienceMultiplier    = patience;
        so.damagedChance         = damaged;
        so.fragileChance         = fragile;
        so.arrivalDelayMultiplier = arrivalMult;

        AssetDatabase.CreateAsset(so, path);
        return so;
    }

    // ─── Environment ─────────────────────────────────────────────────────────

    private static void BuildEnvironment()
    {
        var env = new GameObject("=== Environment ===");

        // Room dimensions: 14 × 11 m, 4 m tall
        const float W = 14f, D = 11f, H = 4f;

        MakeCube("Floor",   env, new Vector3(0, -0.05f, 0),  new Vector3(W, 0.1f, D),  FloorColor);
        MakeCube("Ceiling", env, new Vector3(0, H + 0.05f, 0), new Vector3(W, 0.1f, D), WallColor);
        MakeCube("Wall_Back",  env, new Vector3(0, H * 0.5f, D * 0.5f),  new Vector3(W, H, 0.2f), WallColor);
        MakeCube("Wall_Front", env, new Vector3(0, H * 0.5f, -D * 0.5f), new Vector3(W, H, 0.2f), WallColor);
        MakeCube("Wall_Left",  env, new Vector3(-W * 0.5f, H * 0.5f, 0), new Vector3(0.2f, H, D), WallColor);
        MakeCube("Wall_Right", env, new Vector3(W * 0.5f, H * 0.5f, 0),  new Vector3(0.2f, H, D), WallColor);
    }

    // ─── Managers ────────────────────────────────────────────────────────────

    private static void BuildManagers()
    {
        var mgr = new GameObject("=== Managers ===");

        // MailSystem
        s_mailSystem = new GameObject("MailSystem").AddComponent<MailSystem>();
        s_mailSystem.transform.SetParent(mgr.transform);

        // ScoreManager
        s_scoreManager = new GameObject("ScoreManager").AddComponent<ScoreManager>();
        s_scoreManager.transform.SetParent(mgr.transform);

        // CustomerManager
        s_customerManager = new GameObject("CustomerManager").AddComponent<CustomerManager>();
        s_customerManager.transform.SetParent(mgr.transform);

        // PackageSpawner — position marks the spawn area
        var spawnerGO = new GameObject("PackageSpawner");
        spawnerGO.transform.SetParent(mgr.transform);
        spawnerGO.transform.position = new Vector3(3f, 0f, 1f);
        s_packageSpawner = spawnerGO.AddComponent<PackageSpawner>();
        s_packageSpawner.spawnArea            = spawnerGO.transform;
        s_packageSpawner.availableCompanies   = new[] { s_fastEx, s_budgetCargo, s_fragilePost };
        s_packageSpawner.boxPrefabs           = BuildDefaultBoxPrefabs();

        // DayManager
        s_dayManager = new GameObject("DayManager").AddComponent<DayManager>();
        s_dayManager.transform.SetParent(mgr.transform);

        // InboundDeliveryManager
        var inboundGO = new GameObject("InboundDeliveryManager");
        inboundGO.transform.SetParent(mgr.transform);
        s_inboundDelivery = inboundGO.AddComponent<InboundDeliveryManager>();
        s_inboundDelivery.packageSpawner = s_packageSpawner;
        s_inboundDelivery.mailSystem = s_mailSystem;
    }

    // ─── Player ──────────────────────────────────────────────────────────────

    private static void BuildPlayer()
    {
        // Root
        var playerGO = new GameObject("Player");
        playerGO.transform.position = new Vector3(1.5f, 0f, -0.5f);
        playerGO.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        playerGO.layer = LayerMask.NameToLayer("Default");

        var cc = playerGO.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);

        s_stressSystem     = playerGO.AddComponent<StressSystem>();
        s_balanceIndicator = playerGO.AddComponent<BalanceIndicator>();

        // Camera holder (eye-height pivot)
        var cameraHolder = new GameObject("CameraHolder");
        cameraHolder.transform.SetParent(playerGO.transform);
        cameraHolder.transform.localPosition = new Vector3(0f, 1.65f, 0f);

        // Camera
        var cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(cameraHolder.transform);
        cameraGO.transform.localPosition = Vector3.zero;
        cameraGO.tag = "MainCamera";
        var cam = cameraGO.AddComponent<Camera>();
        cam.fieldOfView = 80f;
        cam.nearClipPlane = 0.1f;
        cameraGO.AddComponent<AudioListener>();

        // URP camera data
        cameraGO.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

        // HoldPoint (in front of camera, slight downward offset)
        var holdPointGO = new GameObject("HoldPoint");
        holdPointGO.transform.SetParent(cameraGO.transform);
        holdPointGO.transform.localPosition = new Vector3(0.32f, -0.38f, 1.05f);

        // CarrySystem lives on the Player root; holds a ref to holdPoint
        var carrySystem = playerGO.AddComponent<CarrySystem>();
        carrySystem.holdPoint        = holdPointGO.transform;
        carrySystem.balanceIndicator = s_balanceIndicator;
        carrySystem.stressSystem     = s_stressSystem;

        // FPC
        s_player = playerGO.AddComponent<FirstPersonController>();
        s_player.cameraTransform = cameraHolder.transform;
        s_player.carrySystem     = carrySystem;
        s_player.stressSystem    = s_stressSystem;

        // PlayerInteraction
        var interaction = playerGO.AddComponent<PlayerInteraction>();
        interaction.cameraTransform = cameraHolder.transform;
        interaction.carrySystem     = carrySystem;
        // crosshairUI assigned in WireReferences
    }

    // ─── Furniture ───────────────────────────────────────────────────────────

    private static void BuildFurniture()
    {
        var furniture = new GameObject("=== Furniture ===");

        // ── Receiving Area marker (visual only, no collider) ─────────────────
        var recv = MakeCube("ReceivingArea_Marker", furniture,
            new Vector3(3f, 0.005f, 1f), new Vector3(4f, 0.01f, 4f),
            new Color(0.85f, 0.75f, 0.45f));
        recv.GetComponent<Collider>().enabled = false;

        // ── Shelf A — tall, 3 tiers, back-left ───────────────────────────────
        BuildShelf(furniture, "Shelf_A",
            position: new Vector3(-4f, 0f, 4.7f),
            width: 3.0f, depth: 0.5f, totalHeight: 2.2f,
            tierCount: 3, defaultLabel: "Fragile / Cold");

        // ── Shelf B — wide, 2 tiers, back-centre ────────────────────────────
        BuildShelf(furniture, "Shelf_B",
            position: new Vector3(0f, 0f, 4.7f),
            width: 4.5f, depth: 0.7f, totalHeight: 1.5f,
            tierCount: 2, defaultLabel: "General");

        // ── Shelf C — narrow, 4 tiers, back-right ───────────────────────────
        BuildShelf(furniture, "Shelf_C",
            position: new Vector3(4.5f, 0f, 4.7f),
            width: 2.0f, depth: 0.4f, totalHeight: 2.6f,
            tierCount: 4, defaultLabel: "Heavy");

        // ── Customer Counter (front-centre) ──────────────────────────────────
        BuildCounter(furniture, new Vector3(0f, 0f, -4.2f));

        // ── Computer Desk (left wall) ────────────────────────────────────────
        BuildComputerDesk(furniture, new Vector3(-5.5f, 0f, 0f));

        // ── Break Area (back-right alcove) ───────────────────────────────────
        BuildBreakArea(furniture, new Vector3(5.5f, 0f, 3.5f));

        BuildDeliveryDock(furniture);
    }

    private static void BuildDeliveryDock(GameObject furniture)
    {
        var dock = new GameObject("DeliveryDock");
        dock.transform.SetParent(furniture.transform);
        dock.transform.position = new Vector3(3f, 0f, 4.8f);

        var truckGO = new GameObject("DeliveryTruck");
        truckGO.transform.SetParent(dock.transform);
        truckGO.transform.localPosition = Vector3.zero;
        s_deliveryTruck = truckGO.AddComponent<DeliveryTruckController>();
    }

    // ── Shelf builder ─────────────────────────────────────────────────────────

    private static void BuildShelf(GameObject parent, string id,
        Vector3 position, float width, float depth, float totalHeight,
        int tierCount, string defaultLabel)
    {
        var root = new GameObject(id);
        root.transform.SetParent(parent.transform);
        root.transform.position = position;

        const float board = 0.05f; // board thickness
        float usableH = totalHeight - board;
        float tierH   = usableH / tierCount;

        // Back panel
        MakeCube("Back", root, new Vector3(0f, totalHeight * 0.5f, depth * 0.5f - 0.025f),
            new Vector3(width, totalHeight, 0.05f), ShelfColor);

        // Left & right uprights
        for (int s = -1; s <= 1; s += 2)
        {
            MakeCube("Side" + s, root,
                new Vector3(s * width * 0.5f, totalHeight * 0.5f, 0f),
                new Vector3(0.05f, totalHeight, depth), ShelfColor);
        }

        // Shelf boards (one per tier + top)
        for (int t = 0; t <= tierCount; t++)
        {
            float y = board * 0.5f + t * tierH;
            MakeCube($"Board_{t}", root,
                new Vector3(0f, y, 0f),
                new Vector3(width, board, depth), ShelfColor);
        }

        // Label signs — one per tier
        var labels = new System.Collections.Generic.List<ShelfLabel>();
        for (int t = 0; t < tierCount; t++)
        {
            float y = board * 0.5f + t * tierH + tierH * 0.5f;
            Vector3 labelPos = new Vector3(0f, y, -depth * 0.5f - 0.04f);
            labels.Add(BuildShelfLabelSign(root, labelPos, defaultLabel, t + 1));
        }

        // Shelf component
        var shelf = root.AddComponent<Shelf>();
        shelf.shelfLabels = labels.ToArray();
    }

    private static ShelfLabel BuildShelfLabelSign(GameObject shelfRoot, Vector3 localPos, string text, int tierIndex = 0)
    {
        var signGO = new GameObject(tierIndex > 0 ? $"LabelSign_T{tierIndex}" : "LabelSign");
        signGO.transform.SetParent(shelfRoot.transform);
        signGO.transform.localPosition = localPos;

        // Small backing quad
        MakeCube("SignBack", signGO, Vector3.zero, new Vector3(1.2f, 0.22f, 0.02f), new Color(0.9f, 0.85f, 0.6f));

        // 3D TextMeshPro
        var textGO = new GameObject("LabelText");
        textGO.transform.SetParent(signGO.transform);
        textGO.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        textGO.transform.localRotation = Quaternion.identity;
        var tmp = textGO.AddComponent<TextMeshPro>();
        tmp.text              = text;
        tmp.fontSize          = 3f;
        tmp.alignment         = TextAlignmentOptions.Center;
        tmp.color             = Color.black;
        tmp.rectTransform.sizeDelta = new Vector2(1.1f, 0.18f);

        // ShelfLabel component — needs ShelfLabelUI, set in WireReferences
        var labelComp = signGO.AddComponent<ShelfLabel>();
        labelComp.labelText3D = tmp;

        // Dedicated interact collider (easier to hit than the thin sign mesh)
        var interactCol = signGO.AddComponent<BoxCollider>();
        interactCol.size = new Vector3(1.3f, 0.3f, 0.15f);
        interactCol.center = Vector3.zero;

        return labelComp;
    }

    // ── Counter ───────────────────────────────────────────────────────────────

    private static void BuildCounter(GameObject parent, Vector3 pos)
    {
        var root = new GameObject("CustomerCounter");
        root.transform.SetParent(parent.transform);
        root.transform.position = pos;

        // Counter body
        MakeCube("Body",  root, new Vector3(0f, 0.5f, 0f),   new Vector3(3f, 1.0f, 0.6f), CounterColor);
        MakeCube("Front", root, new Vector3(0f, 0.3f, -0.3f), new Vector3(3f, 0.6f, 0.05f), CounterColor);
        // Divider
        MakeCube("Divider", root, new Vector3(0f, 1.2f, 0f), new Vector3(3f, 0.4f, 0.1f), CounterColor);

        // Customer waiting spot marker (trigger)
        var spotGO = new GameObject("CustomerSpot");
        spotGO.transform.SetParent(root.transform);
        spotGO.transform.localPosition = new Vector3(0f, 0f, -1.2f);
        var sc = spotGO.AddComponent<BoxCollider>();
        sc.isTrigger = true;
        sc.size      = new Vector3(1.5f, 2f, 0.5f);

        s_customerManager.counterPosition = spotGO.transform;
    }

    // ── Computer Desk ─────────────────────────────────────────────────────────

    private static void BuildComputerDesk(GameObject parent, Vector3 pos)
    {
        var root = new GameObject("ComputerDesk");
        root.transform.SetParent(parent.transform);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

        // Desk surface
        MakeCube("Surface", root, new Vector3(0f, 0.75f, 0f), new Vector3(1.6f, 0.06f, 0.8f), DeskColor);
        // Legs
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
            MakeCube($"Leg{x}{z}", root, new Vector3(x * 0.72f, 0.37f, z * 0.36f),
                new Vector3(0.06f, 0.74f, 0.06f), DeskColor);

        // Monitor prop
        var monitorGO = MakeCube("Monitor", root, new Vector3(0f, 1.1f, -0.2f),
            new Vector3(0.8f, 0.5f, 0.06f), new Color(0.1f, 0.1f, 0.1f));
        MakeCube("Screen", monitorGO, new Vector3(0f, 0f, -0.04f),
            new Vector3(0.74f, 0.44f, 0.01f), new Color(0.2f, 0.5f, 0.9f));

        // Interaction collider + ComputerTerminal
        var terminalGO = new GameObject("Terminal");
        terminalGO.transform.SetParent(root.transform);
        terminalGO.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        var bc = terminalGO.AddComponent<BoxCollider>();
        bc.size = new Vector3(1.6f, 0.5f, 0.8f);
        var terminal = terminalGO.AddComponent<ComputerTerminal>();
        terminal.mailSystem      = s_mailSystem;
        // computerUI and playerController wired in WireReferences
    }

    // ── Break Area ────────────────────────────────────────────────────────────

    private static void BuildBreakArea(GameObject parent, Vector3 pos)
    {
        var root = new GameObject("BreakArea");
        root.transform.SetParent(parent.transform);
        root.transform.position = pos;

        // Simple table and chair
        MakeCube("Table",     root, new Vector3(0f, 0.4f, 0f),   new Vector3(1.0f, 0.06f, 0.7f), BreakColor);
        MakeCube("TableLeg1", root, new Vector3(-0.45f, 0.2f, 0.3f),  new Vector3(0.06f, 0.4f, 0.06f), BreakColor);
        MakeCube("TableLeg2", root, new Vector3(0.45f, 0.2f, 0.3f),   new Vector3(0.06f, 0.4f, 0.06f), BreakColor);
        MakeCube("TableLeg3", root, new Vector3(-0.45f, 0.2f, -0.3f), new Vector3(0.06f, 0.4f, 0.06f), BreakColor);
        MakeCube("TableLeg4", root, new Vector3(0.45f, 0.2f, -0.3f),  new Vector3(0.06f, 0.4f, 0.06f), BreakColor);
        MakeCube("Chair",     root, new Vector3(0f, 0.25f, -0.7f),    new Vector3(0.5f, 0.06f, 0.5f), BreakColor);

        // Interaction zone (trigger)
        var zoneGO = new GameObject("BreakZone");
        zoneGO.transform.SetParent(root.transform);
        zoneGO.transform.localPosition = new Vector3(0f, 0f, -0.5f);
        var bc = zoneGO.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(2f, 2f, 1.5f);
        var ba = zoneGO.AddComponent<BreakArea>();
        ba.stressSystem = s_stressSystem;
    }

    // ─── Customer Prefab ─────────────────────────────────────────────────────

    private static void CreateCustomerPrefab()
    {
        const string prefabPath = "Assets/Prefabs/Customer.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;

        // Capsule body
        var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cap.name = "Customer";
        cap.GetComponent<Renderer>().sharedMaterial.color = new Color(0.3f, 0.6f, 0.9f);
        cap.GetComponent<CapsuleCollider>().height = 1.8f;
        cap.GetComponent<CapsuleCollider>().height = 1.8f;
        var customer = cap.AddComponent<Customer>();

        var zoneGO = new GameObject("DeliveryZone");
        zoneGO.transform.SetParent(cap.transform);
        zoneGO.transform.localPosition = new Vector3(0f, 0.35f, 0.85f);
        var zoneCol = zoneGO.AddComponent<BoxCollider>();
        zoneCol.isTrigger = true;
        zoneCol.size = new Vector3(0.6f, 0.12f, 0.45f);
        var zone = zoneGO.AddComponent<CustomerDeliveryZone>();
        customer.deliveryZone = zone;
        zone.customer = customer;

        var trayVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trayVisual.name = "TrayVisual";
        trayVisual.transform.SetParent(zoneGO.transform);
        trayVisual.transform.localPosition = Vector3.zero;
        trayVisual.transform.localScale = new Vector3(0.58f, 0.03f, 0.42f);
        Object.DestroyImmediate(trayVisual.GetComponent<Collider>());
        trayVisual.GetComponent<Renderer>().sharedMaterial.color = new Color(0.72f, 0.58f, 0.42f);
        zone.highlightRenderers = new[] { trayVisual.GetComponent<Renderer>() };

        // Name tag (TMP 3D)
        var tagGO = new GameObject("NameTag");
        tagGO.transform.SetParent(cap.transform);
        tagGO.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var tmp = tagGO.AddComponent<TextMeshPro>();
        tmp.text      = "Customer";
        tmp.fontSize  = 2.5f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(2f, 0.4f);

        PrefabUtility.SaveAsPrefabAsset(cap, prefabPath);
        Object.DestroyImmediate(cap);
    }

    // ─── UI ──────────────────────────────────────────────────────────────────

    private static void BuildUI()
    {
        CreateCustomerPrefab();

        var canvasGO = new GameObject("UICanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        canvasGO.AddComponent<CanvasScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Always-active host so UI scripts Awake/Start run even while panels are hidden.
        var uiHost = new GameObject("UIManager");
        uiHost.transform.SetParent(canvasGO.transform, false);

        // ─ Crosshair ──────────────────────────────────────────────────────
        var crosshairGO = new GameObject("Crosshair");
        crosshairGO.transform.SetParent(canvasGO.transform, false);
        s_crosshairUI = crosshairGO.AddComponent<CrosshairUI>();

        // Dot
        var dotGO = new GameObject("Dot");
        dotGO.transform.SetParent(crosshairGO.transform, false);
        var dotImg = dotGO.AddComponent<Image>();
        dotImg.color = Color.white;
        SetRect(dotGO, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(6f, 6f));

        // Interact hint
        var hintGO = AddTMPText(crosshairGO, "InteractHint", "",
            Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
            new Vector2(400f, 30f), new Vector2(0f, -36f), 18f);
        s_crosshairUI.interactHintText = hintGO.GetComponent<TextMeshProUGUI>();

        // ─ Shelf Label UI ─────────────────────────────────────────────────
        s_shelfLabelUI = BuildShelfLabelPanel(uiHost);

        // ─ Computer UI ────────────────────────────────────────────────────
        s_computerUI = BuildComputerPanel(uiHost);

        // ─ Balance UI ─────────────────────────────────────────────────────
        s_balanceUI = BuildBalancePanel(uiHost);

        // ─ Day Clock UI ───────────────────────────────────────────────────
        s_dayClockUI = BuildDayClockPanel(uiHost);

        // ─ Day Report UI ──────────────────────────────────────────────────
        s_dayReportUI = BuildDayReportPanel(uiHost);
    }

    private static T AddUIController<T>(GameObject host) where T : MonoBehaviour =>
        host.AddComponent<T>();

    // ── Shelf Label Panel ─────────────────────────────────────────────────────

    private static ShelfLabelUI BuildShelfLabelPanel(GameObject uiHost)
    {
        var panelGO = MakePanel(uiHost, "ShelfLabelPanel", new Color(0.1f, 0.1f, 0.1f, 0.85f),
            new Vector2(300f, 120f), Vector2.zero);

        AddTMPText(panelGO, "Title", "Shelf Label",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(280f, 30f), new Vector2(0f, -20f), 18f);

        // Legacy InputField
        var ifGO = new GameObject("InputField");
        ifGO.transform.SetParent(panelGO.transform, false);
        SetRect(ifGO, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(260f, 36f), new Vector2(0f, 8f));
        var bg = ifGO.AddComponent<Image>();
        bg.color = new Color(0.2f, 0.2f, 0.2f);
        var inputField = ifGO.AddComponent<InputField>();

        // Input field needs a child text
        var textChild = new GameObject("Text");
        textChild.transform.SetParent(ifGO.transform, false);
        SetRect(textChild, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var inputText = textChild.AddComponent<Text>();
        inputText.color     = Color.white;
        inputText.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        inputText.fontSize  = 16;
        inputField.textComponent = inputText;

        // Confirm button
        var btnGO = MakeButton(panelGO, "ConfirmBtn", "Confirm",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(120f, 32f), new Vector2(0f, 20f));

        var ui = AddUIController<ShelfLabelUI>(uiHost);
        ui.panelRoot        = panelGO;
        ui.inputField       = inputField;
        ui.confirmButton    = btnGO.GetComponent<Button>();
        ui.playerController = null; // wired in WireReferences

        panelGO.SetActive(false);
        return ui;
    }

    // ── Computer Panel ────────────────────────────────────────────────────────

    private static ComputerUI BuildComputerPanel(GameObject uiHost)
    {
        var panelGO = MakePanel(uiHost, "ComputerPanel", new Color(0.08f, 0.12f, 0.16f, 0.95f),
            new Vector2(700f, 520f), Vector2.zero);

        // Title
        AddTMPText(panelGO, "Title", "— DEPOT MAIL SYSTEM —",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(680f, 36f), new Vector2(0f, -22f), 22f);

        // Instruction
        AddTMPText(panelGO, "Hint", "Press [E] or [Esc] to close",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(680f, 24f), new Vector2(0f, 18f), 14f);

        // Scroll list container
        var scrollGO = new GameObject("Scroll");
        scrollGO.transform.SetParent(panelGO.transform, false);
        SetRect(scrollGO, new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.88f),
            new Vector2(0.5f, 0.5f), Vector2.zero);
        var scrollImg = scrollGO.AddComponent<Image>();
        scrollImg.color = new Color(0.05f, 0.08f, 0.12f, 0.9f);

        var viewportGO = new GameObject("Viewport");
        viewportGO.transform.SetParent(scrollGO.transform, false);
        SetRect(viewportGO, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var mask = viewportGO.AddComponent<Mask>();
        mask.showMaskGraphic = false;
        viewportGO.AddComponent<Image>();

        var contentGO = new GameObject("Content");
        contentGO.transform.SetParent(viewportGO.transform, false);
        SetRect(contentGO, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f));
        var vlg = contentGO.AddComponent<VerticalLayoutGroup>();
        vlg.spacing             = 4f;
        vlg.childControlHeight  = true;
        vlg.childControlWidth   = true;
        vlg.childForceExpandWidth = true;
        var csf = contentGO.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = scrollGO.AddComponent<ScrollRect>();
        sr.content   = contentGO.GetComponent<RectTransform>();
        sr.viewport  = viewportGO.GetComponent<RectTransform>();
        sr.horizontal = false;

        // Create PackageRow prefab if not present
        var rowPrefab = BuildPackageRowPrefab();

        var ui = AddUIController<ComputerUI>(uiHost);
        ui.panelRoot            = panelGO;
        ui.packageListContainer = contentGO.transform;
        ui.packageRowPrefab     = rowPrefab;

        panelGO.SetActive(false);
        return ui;
    }

    private static PackagePrefabEntry[] BuildDefaultBoxPrefabs()
    {
        const string boxRoot = "Assets/Game Assets/Aegis77/Cardboard Boxes/Prefabs";

        GameObject LoadBox(string fileName) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{boxRoot}/{fileName}.prefab");

        return new[]
        {
            new PackagePrefabEntry { prefab = LoadBox("Box 1"), weightRange = new Vector2(0.5f, 6f) },
            new PackagePrefabEntry { prefab = LoadBox("Box 2"), weightRange = new Vector2(1f, 9f) },
            new PackagePrefabEntry { prefab = LoadBox("Box 3"), weightRange = new Vector2(0.3f, 3.5f) },
            new PackagePrefabEntry { prefab = LoadBox("Box 4"), weightRange = new Vector2(1.5f, 12f) },
            new PackagePrefabEntry { prefab = LoadBox("Box 5"), weightRange = new Vector2(0.8f, 8f) },
        };
    }

    private static GameObject BuildPackageRowPrefab()
    {
        const string path = "Assets/Prefabs/PackageRow.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var rowGO = new GameObject("PackageRow");
        SetRect(rowGO, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f));
        var bg = rowGO.AddComponent<Image>();
        bg.color = new Color(0.12f, 0.18f, 0.24f);
        var hlg = rowGO.AddComponent<HorizontalLayoutGroup>();
        hlg.padding       = new RectOffset(8, 8, 4, 4);
        hlg.spacing       = 8f;
        hlg.childControlHeight = true;
        hlg.childForceExpandHeight = true;

        var infoGO  = AddTMPText(rowGO, "InfoText", "Package Info",
            Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(0f, 0f), Vector2.zero, 13f);
        var infoLE  = infoGO.AddComponent<LayoutElement>();
        infoLE.flexibleWidth = 1f;
        var infoTMP = infoGO.GetComponent<TextMeshProUGUI>();
        infoTMP.overflowMode = TextOverflowModes.Ellipsis;

        var statusGO = AddTMPText(rowGO, "StatusText", "Pending",
            Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(90f, 0f), Vector2.zero, 13f);
        var statusLE = statusGO.AddComponent<LayoutElement>();
        statusLE.preferredWidth = 90f;

        var btnGO = MakeButton(rowGO, "SendBtn", "Send",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(80f, 40f), Vector2.zero);
        var btnLE = btnGO.AddComponent<LayoutElement>();
        btnLE.preferredWidth = 80f;

        var rowUI = rowGO.AddComponent<PackageRowUI>();
        rowUI.packageInfoText = infoGO.GetComponent<TextMeshProUGUI>();
        rowUI.statusText      = statusGO.GetComponent<TextMeshProUGUI>();
        rowUI.sendButton      = btnGO.GetComponent<Button>();

        var prefab = PrefabUtility.SaveAsPrefabAsset(rowGO, path);
        Object.DestroyImmediate(rowGO);
        return prefab;
    }

    // ── Balance Panel ─────────────────────────────────────────────────────────

    private static BalanceUI BuildBalancePanel(GameObject uiHost)
    {
        var panelGO = new GameObject("BalancePanel");
        panelGO.transform.SetParent(uiHost.transform, false);
        var rt = panelGO.GetComponent<RectTransform>();
        if (rt == null) rt = panelGO.AddComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0.5f, 0f);
        rt.anchorMax        = new Vector2(0.5f, 0f);
        rt.pivot            = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 50f);
        rt.sizeDelta        = new Vector2(80f, 80f);

        // Outer ring
        var ringGO = new GameObject("Ring");
        ringGO.transform.SetParent(panelGO.transform, false);
        SetRect(ringGO, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var ring = ringGO.AddComponent<Image>();
        ring.color = new Color(1f, 1f, 1f, 0.25f);

        // Indicator dot
        var dotGO = new GameObject("BalanceDot");
        dotGO.transform.SetParent(panelGO.transform, false);
        SetRect(dotGO, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(12f, 12f));
        var dot = dotGO.AddComponent<Image>();
        dot.color = Color.red;

        var ui = AddUIController<BalanceUI>(uiHost);
        ui.panelRoot    = panelGO;
        ui.indicatorDot = dotGO.GetComponent<RectTransform>();
        // balanceIndicator wired in WireReferences

        panelGO.SetActive(false);
        return ui;
    }

    // ── Day Clock Panel ───────────────────────────────────────────────────────

    private static DayClockUI BuildDayClockPanel(GameObject uiHost)
    {
        var panelGO = MakePanel(uiHost, "DayClockPanel",
            new Color(0.05f, 0.06f, 0.08f, 0.72f),
            new Vector2(150f, 40f), new Vector2(1f, 1f));

        var panelRect = panelGO.GetComponent<RectTransform>();
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = new Vector2(-24f, -24f);

        var clock = AddTMPText(panelGO, "ClockText", "09:00 AM",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(130f, 30f), Vector2.zero, 20f);
        clock.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;

        var ui = AddUIController<DayClockUI>(uiHost);
        ui.clockText = clock.GetComponent<TextMeshProUGUI>();
        return ui;
    }

    // ── Day Report Panel ──────────────────────────────────────────────────────

    private static DayReportUI BuildDayReportPanel(GameObject uiHost)
    {
        var panelGO = MakePanel(uiHost, "DayReportPanel", new Color(0.05f, 0.05f, 0.08f, 0.96f),
            new Vector2(480f, 520f), Vector2.zero);

        float y = -50f;
        const float step = -44f;

        var title   = MakeReportLine(panelGO, "Title",   "=== END OF DAY ===", y, 26f); y += step * 0.8f;
        var correct = MakeReportLine(panelGO, "Correct", "",                   y, 18f); y += step;
        var wrong   = MakeReportLine(panelGO, "Wrong",   "",                   y, 18f); y += step;
        var damaged = MakeReportLine(panelGO, "Damaged", "",                   y, 18f); y += step;
        var broken  = MakeReportLine(panelGO, "Broken",  "",                   y, 18f); y += step;
        var avgWait = MakeReportLine(panelGO, "AvgWait", "",                   y, 18f); y += step;
        var score   = MakeReportLine(panelGO, "Score",   "",                   y, 24f); y += step;
        var stress  = MakeReportLine(panelGO, "Stress",  "",                   y, 18f);

        var closeBtn = MakeButton(panelGO, "CloseBtn", "Close",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(140f, 38f), new Vector2(0f, 24f));

        var ui = AddUIController<DayReportUI>(uiHost);
        ui.panelRoot     = panelGO;
        ui.titleText     = title.GetComponent<TextMeshProUGUI>();
        ui.correctText   = correct.GetComponent<TextMeshProUGUI>();
        ui.wrongText     = wrong.GetComponent<TextMeshProUGUI>();
        ui.damagedText   = damaged.GetComponent<TextMeshProUGUI>();
        ui.brokenText    = broken.GetComponent<TextMeshProUGUI>();
        ui.avgWaitText   = avgWait.GetComponent<TextMeshProUGUI>();
        ui.scoreText     = score.GetComponent<TextMeshProUGUI>();
        ui.stressText    = stress.GetComponent<TextMeshProUGUI>();
        ui.closeButton   = closeBtn.GetComponent<Button>();
        // playerController wired in WireReferences

        panelGO.SetActive(false);
        return ui;
    }

    // ─── Wire References ─────────────────────────────────────────────────────

    private static void WireReferences()
    {
        // ScoreManager needs StressSystem
        s_scoreManager.stressSystem = s_stressSystem;

        // CustomerManager
        s_customerManager.mailSystem      = s_mailSystem;
        s_customerManager.scoreManager    = s_scoreManager;
        s_customerManager.stressSystem    = s_stressSystem;
        var custPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Customer.prefab");
        s_customerManager.customerPrefab  = custPrefab;

        // DayManager
        s_dayManager.inboundDelivery = s_inboundDelivery;
        s_dayManager.packageSpawner  = s_packageSpawner;
        s_dayManager.mailSystem      = s_mailSystem;
        s_dayManager.customerManager = s_customerManager;
        s_dayManager.scoreManager    = s_scoreManager;
        s_dayManager.dayReportUI     = s_dayReportUI;

        // Inbound delivery
        if (s_inboundDelivery != null)
            s_inboundDelivery.truck = s_deliveryTruck;

        // Day clock
        if (s_dayClockUI != null)
            s_dayClockUI.dayManager = s_dayManager;

        // BalanceUI
        s_balanceUI.balanceIndicator = s_balanceIndicator;

        // UI panels need player controller
        if (s_shelfLabelUI != null)
            s_shelfLabelUI.playerController = s_player;
        s_dayReportUI.playerController = s_player;

        // ComputerTerminal — find and wire
        var terminal = Object.FindFirstObjectByType<ComputerTerminal>();
        if (terminal != null)
        {
            terminal.computerUI       = s_computerUI;
            terminal.playerController = s_player;
        }

        if (s_computerUI != null)
            s_computerUI.playerController = s_player;

        // PlayerInteraction — crosshairUI
        var interaction = Object.FindFirstObjectByType<PlayerInteraction>();
        if (interaction != null)
            interaction.crosshairUI = s_crosshairUI;

        var carrySystem = Object.FindFirstObjectByType<CarrySystem>();
        if (carrySystem != null)
            carrySystem.inboundDelivery = s_inboundDelivery;

        // ShelfLabels — assign shelfLabelUI
        foreach (var label in Object.FindObjectsByType<ShelfLabel>(FindObjectsSortMode.None))
            label.shelfLabelUI = s_shelfLabelUI;

        Debug.Log("[DepotSceneBuilder] All references wired.");
    }

    // ─── UI Helpers ──────────────────────────────────────────────────────────

    private static GameObject MakePanel(GameObject parent, string name, Color bg,
        Vector2 size, Vector2 anchor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.color = bg;
        SetRect(go, anchor, anchor, new Vector2(0.5f, 0.5f), size);
        return go;
    }

    private static GameObject AddTMPText(GameObject parent, string name, string text,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sz,
        Vector2 offset, float fontSize = 16f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = fontSize;
        tmp.color     = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin        = anchorMin;
        rt.anchorMax        = anchorMax;
        rt.pivot            = pivot;
        rt.sizeDelta        = sz;
        rt.anchoredPosition = offset;
        return go;
    }

    private static GameObject MakeReportLine(GameObject parent, string name, string text,
        float anchoredY, float fontSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = fontSize;
        tmp.color     = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0.5f, 1f);
        rt.anchorMax        = new Vector2(0.5f, 1f);
        rt.pivot            = new Vector2(0.5f, 1f);
        rt.sizeDelta        = new Vector2(420f, 32f);
        rt.anchoredPosition = new Vector2(0f, anchoredY);
        return go;
    }

    private static GameObject MakeButton(GameObject parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sz, Vector2 offset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.5f, 0.85f);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        SetRect(go, anchorMin, anchorMax, pivot, sz, offset);

        var txtGO = new GameObject("Text");
        txtGO.transform.SetParent(go.transform, false);
        SetRect(txtGO, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var t = txtGO.AddComponent<TextMeshProUGUI>();
        t.text      = label;
        t.fontSize  = 15f;
        t.color     = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        return go;
    }

    private static void SetRect(GameObject go,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 sizeDelta, Vector2 anchoredPos = default)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
        rt.anchorMin        = anchorMin;
        rt.anchorMax        = anchorMax;
        rt.pivot            = pivot;
        rt.sizeDelta        = sizeDelta;
        rt.anchoredPosition = anchoredPos;
    }

    // ─── Primitive Helpers ───────────────────────────────────────────────────

    private static GameObject MakeCube(string name, GameObject parent,
        Vector3 localPos, Vector3 localScale, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = localPos;
        go.transform.localScale    = localScale;
        go.transform.localRotation = Quaternion.identity;

        var rend = go.GetComponent<Renderer>();
        var mat  = new Material(rend.sharedMaterial) { color = color };
        rend.sharedMaterial = mat;
        return go;
    }

}
#endif
