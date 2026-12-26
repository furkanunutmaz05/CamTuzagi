using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class GameSetupBuilder
{
    private const string LevelFolder = "Assets/_Project/ScriptableObjects/Levels";
    private const string CatalogPath = LevelFolder + "/LevelCatalog.asset";
    private const string GameScenePath = "Assets/_Project/Scenes/CityBlock.unity";
    private const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

    public static void BuildMenuVideoBackground(RectTransform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var c = root.GetChild(i);
            if (c.name == "Arkaplan" || c.name == "Karartma" || c.name.StartsWith("Bina")) Object.DestroyImmediate(c.gameObject);
        }

        var bgGo = new GameObject("Arkaplan", typeof(RectTransform), typeof(RawImage), typeof(MenuVideoBackground));
        var bg = (RectTransform)bgGo.transform;
        bg.SetParent(root, false);
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = Vector2.zero; bg.offsetMax = Vector2.zero;
        bg.SetSiblingIndex(0);
        var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/_Project/Video/MenuBackground.mp4");
        var so = new SerializedObject(bgGo.GetComponent<MenuVideoBackground>());
        so.FindProperty("clip").objectReferenceValue = clip;
        so.ApplyModifiedPropertiesWithoutUndo();

        var dimGo = new GameObject("Karartma", typeof(RectTransform), typeof(Image));
        var dim = (RectTransform)dimGo.transform;
        dim.SetParent(root, false);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = Vector2.zero; dim.offsetMax = Vector2.zero;
        dim.SetSiblingIndex(1);
        var img = dimGo.GetComponent<Image>();
        img.color = new Color(0.02f, 0.04f, 0.08f, 0.4f);
        img.raycastTarget = false;
    }

    private static readonly Color PanelColor = new Color(0.07f, 0.1f, 0.14f, 0.94f);
    private static readonly Color ButtonColor = new Color(0.16f, 0.36f, 0.55f, 1f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);

    [MenuItem("Cam Tuzağı/Kurulum/1 Bölüm varlıkları")]
    public static void BuildLevelAssets()
    {
        if (!AssetDatabase.IsValidFolder(LevelFolder))
            AssetDatabase.CreateFolder("Assets/_Project/ScriptableObjects", "Levels");

        var levels = new List<LevelData>
        {
            Level("Level0_Egitim", 0, "Bahçedeki pencere",
                "Kontrolleri öğren: parktan havalan, parlayan halkaya uç. Sonra parkın yanındaki binaya önlem yerleştir.",
                "Cam görünmezdir: kuş camı değil, camın arkasını ya da camda yansıyanı görür.",
                new Vector3(20f, 8f, 20f), 45f, new Vector3(60f, 15f, 60f), 8f,
                new[]
                {
                    "W/S ile burnu indir ve kaldır, A/D ile sağa sola dön.",
                    "Space ile kanat çırp: hızlanır ve yükselirsin. Shift'e basılı tutarak süzül.",
                    "Sarı ışık sütununu bul ve halkanın içinden geç.",
                    "Camlara dikkat! Kuş gibi sen de camı fark etmekte zorlanacaksın.",
                    "Yere konabilirsin: yerde W/S/A/D ile yürü, Space ile zıpla (engeli aşar), art arda iki kez Space ile havalan.",
                    "Parktaki kişilerin (Kemal Bey ve diğerleri) yanına konup T ile konuş. Kemal Bey'den yem isteyebilir, sorularını bilip bütçe kazanabilirsin."
                },
                new[] { 12f }, 7, new Vector3(80f, 15f, 25f), 60f, 0f,
                20, new Vector3(80f, 12f, 60f), new Vector3(25f, 8f, 8f), new Vector3(80f, 10f, -3f), new Vector3(25f, 10f, 6f),
                new[]
                {
                    "Kuşlar camı göremez; camda yansıyan gökyüzünü ya da ağacı gerçek sanıp ona doğru uçar.",
                    "Çarpan kuşların çoğu hemen uçup gider ama iç yaralanmalarla sonradan ölebilir; sorun bu yüzden gözden kaçar."
                }),

            Level("Level1_ParkOfis", 1, "Park kenarındaki ofis",
                "Parkın doğusundaki ofislerin büyük camları ağaçları yansıtıyor. Kuşlar güneydeki yoldan kuzeydeki yola, ofis bloğunun arasından geçmeye çalışıyor.",
                "Ağaç yansıması tuzağı: camda yansıyan ağaç kuşa gerçek bir sığınak gibi görünür.",
                new Vector3(15f, 12f, 45f), 100f, new Vector3(135f, 15f, 30f), 8f, null,
                new[] { 13f }, 8, new Vector3(97f, 18f, 30f), 80f, 0f,
                30, new Vector3(97f, 12f, -3f), new Vector3(50f, 12f, 6f), new Vector3(97f, 14f, 60f), new Vector3(50f, 6f, 8f),
                new[]
                {
                    "Avrupa ve Kuzey Amerika'da her yıl yüz milyonlarca kuşun cama çarparak öldüğü tahmin ediliyor.",
                    "Camın önündeki ağaçlar yansıdığında kuş için cephe bir 'orman' gibi görünür. Çarpmaların çoğu ağaç hizasında, alçak katlarda olur.",
                    "Desen aralıkları sık olmalı (yaklaşık 5 cm). Tek bir yırtıcı kuş çıkartması yetmez."
                }),

            Level("Level2_SabahAksam", 2, "Sabah ve akşam",
                "Doğu yakasındaki gökdelenler sabah doğudan, akşam batıdan güneş alıyor. Simülasyon sabah 08:00 ve akşam 18:00'de koşulur.",
                "Yansıma güneş açısıyla değişir: sabah riskli olan cephe akşam güvenli olabilir. Risk haritasını (R) iki saat için düşün.",
                new Vector3(180f, 20f, 60f), 60f, new Vector3(250f, 20f, 97f), 9f, null,
                new[] { 8f, 18f }, 9, new Vector3(210f, 25f, 97f), 90f, 90f,
                36, new Vector3(180f, 14f, 97f), new Vector3(8f, 16f, 60f), new Vector3(250f, 14f, 97f), new Vector3(15f, 16f, 60f),
                new[]
                {
                    "Camın yansıttığı ışık bakış açısıyla artar (Fresnel etkisi): yatık açıdan bakınca cam aynaya dönüşür.",
                    "Güneşe dönük cephe parlak gökyüzünü ve bulutları yansıtır; kuş orayı açık hava sanır.",
                    "Kuşlar en çok sabah erken saatlerde, beslenirken ve göç sırasında hareketlidir."
                }),

            Level("Level3_Gokdelen", 3, "Gökdelen ve köşe camları",
                "Gökdelen kümesinde camlar köşelerde birleşiyor. Karşıdan bakınca binanın içinden geçilebilir gibi görünüyor.",
                "Köşe camları ve karşılıklı camlar 'geçit' yanılsaması yaratır: kuş camın ardındaki gökyüzüne uçar.",
                new Vector3(140f, 40f, 140f), 225f, new Vector3(60f, 30f, 60f), 9f, null,
                new[] { 11f }, 10, new Vector3(98f, 30f, 98f), 110f, 45f,
                36, new Vector3(137f, 30f, 100f), new Vector3(8f, 40f, 60f), new Vector3(58f, 30f, 100f), new Vector3(8f, 40f, 60f),
                new[]
                {
                    "Köşeden köşeye uzanan saydam camlar arkadaki gökyüzünü gösterir; kuş orada açık bir geçit görür.",
                    "New York (2019) ve Toronto gibi şehirler yeni binalarda kuş dostu cam kullanımını zorunlu tuttu.",
                    "UV yansıtan çıkartmalar insana soluk görünür, kuşlar ise morötesi ışığı gördüğü için onları fark eder."
                })
        };

        var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        var so = new SerializedObject(catalog);
        var arr = so.FindProperty("levels");
        arr.arraySize = levels.Count;
        for (int i = 0; i < levels.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        int blocked = 0;
        foreach (var l in levels)
        {
            if (Physics.CheckSphere(l.PlayerStart, 2f)) { blocked++; Debug.LogWarning($"[Kurulum] {l.name}: başlangıç dolu"); }
            if (Physics.CheckSphere(l.GoalPosition, l.GoalRadius * 0.5f)) { blocked++; Debug.LogWarning($"[Kurulum] {l.name}: hedef dolu"); }
            if (Physics.CheckBox(l.StartZoneCenter, l.StartZoneSize * 0.5f)) { blocked++; Debug.LogWarning($"[Kurulum] {l.name}: başlangıç bölgesi dolu"); }
            if (Physics.CheckBox(l.TargetZoneCenter, l.TargetZoneSize * 0.5f)) { blocked++; Debug.LogWarning($"[Kurulum] {l.name}: hedef bölgesi dolu"); }
        }
        Debug.Log($"[Kurulum] {levels.Count} bölüm ve katalog yazıldı; dolu nokta: {blocked}");
    }

    private static LevelData Level(string file, int number, string title, string description, string lesson,
        Vector3 start, float yaw, Vector3 goal, float goalRadius, string[] hints,
        float[] hours, int budget, Vector3 focus, float distance, float archYaw,
        int birds, Vector3 sc, Vector3 ss, Vector3 tc, Vector3 ts, string[] facts)
    {
        string path = $"{LevelFolder}/{file}.asset";
        var data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<LevelData>();
            AssetDatabase.CreateAsset(data, path);
        }
        var so = new SerializedObject(data);
        so.FindProperty("number").intValue = number;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("description").stringValue = description;
        so.FindProperty("lesson").stringValue = lesson;
        so.FindProperty("playerStart").vector3Value = start;
        so.FindProperty("playerYaw").floatValue = yaw;
        so.FindProperty("goalPosition").vector3Value = goal;
        so.FindProperty("goalRadius").floatValue = goalRadius;
        SetStrings(so.FindProperty("tutorialHints"), hints);
        var h = so.FindProperty("hours");
        h.arraySize = hours.Length;
        for (int i = 0; i < hours.Length; i++) h.GetArrayElementAtIndex(i).floatValue = hours[i];
        so.FindProperty("budget").intValue = budget;
        so.FindProperty("architectFocus").vector3Value = focus;
        so.FindProperty("architectDistance").floatValue = distance;
        so.FindProperty("architectYaw").floatValue = archYaw;
        so.FindProperty("birdCount").intValue = birds;
        so.FindProperty("simulationSeed").intValue = 1000 + number * 17;
        so.FindProperty("startZoneCenter").vector3Value = sc;
        so.FindProperty("startZoneSize").vector3Value = ss;
        so.FindProperty("targetZoneCenter").vector3Value = tc;
        so.FindProperty("targetZoneSize").vector3Value = ts;
        SetStrings(so.FindProperty("facts"), facts);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        return data;
    }

    private static void SetStrings(SerializedProperty p, string[] values)
    {
        values ??= new string[0];
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).stringValue = values[i];
    }

    [MenuItem("Cam Tuzağı/Kurulum/2 Oyun sahnesi (CityBlock)")]
    public static void BuildGameScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != GameScenePath)
        {
            Debug.LogError("[Kurulum] Önce CityBlock sahnesini aç.");
            return;
        }
        var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);

        var gm = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
        var birdCtrl = Object.FindAnyObjectByType<BirdController>(FindObjectsInactive.Include);
        var birdCol = birdCtrl.GetComponent<BirdCollision>();
        var sun = Object.FindAnyObjectByType<SunController>(FindObjectsInactive.Include);
        var budget = Object.FindAnyObjectByType<Budget>(FindObjectsInactive.Include);
        var placer = Object.FindAnyObjectByType<MitigationPlacer>(FindObjectsInactive.Include);
        var archCam = Object.FindAnyObjectByType<ArchitectCameraController>(FindObjectsInactive.Include);
        var spawner = Object.FindAnyObjectByType<BirdSpawner>(FindObjectsInactive.Include);
        var runner = Object.FindAnyObjectByType<SimulationRunner>(FindObjectsInactive.Include);
        var result = Object.FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);
        var hud = GameObject.Find("HUD").transform;

        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "HUD (1)" && go.activeSelf) go.SetActive(false);

        Set(gm, "debugSkipKey", p => p.boolValue = false);

        Set(runner, "sun", p => p.objectReferenceValue = sun);
        Set(placer, "panelsPerCostUnit", p => p.intValue = 20);

        var goal = FindOrCreateRoot<LevelGoal>("LevelGoal");
        Set(goal, "gameManager", p => p.objectReferenceValue = gm);
        Set(goal, "bird", p => p.objectReferenceValue = birdCtrl.transform);

        var loader = FindOrCreateRoot<LevelLoader>("LevelLoader");
        Set(loader, "catalog", p => p.objectReferenceValue = catalog);
        Set(loader, "bird", p => p.objectReferenceValue = birdCtrl);
        Set(loader, "birdCollision", p => p.objectReferenceValue = birdCol);
        Set(loader, "goal", p => p.objectReferenceValue = goal);
        Set(loader, "sun", p => p.objectReferenceValue = sun);
        Set(loader, "budget", p => p.objectReferenceValue = budget);
        Set(loader, "architectCamera", p => p.objectReferenceValue = archCam);
        Set(loader, "spawner", p => p.objectReferenceValue = spawner);
        Set(loader, "runner", p => p.objectReferenceValue = runner);

        if (birdCtrl.GetComponent<BirdAudio>() == null) birdCtrl.gameObject.AddComponent<BirdAudio>();

        var levelHudRt = FindOrCreateUi(hud, "LevelHud");
        Stretch(levelHudRt);
        var levelHud = GetOrAdd<LevelHud>(levelHudRt.gameObject);
        var goalText = Text(levelHudRt, "GoalText", "", 34, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 50f));
        var phaseText = Text(levelHudRt, "PhaseText", "", 34, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 50f));
        var hintBg = Panel(levelHudRt, "HintBg", new Color(0f, 0f, 0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1300f, 90f));
        var hintText = Text(hintBg, "HintText", "", 30, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 90f));
        hintText.fontStyle = FontStyles.Bold;
        hintText.color = new Color(1f, 0.93f, 0.6f);
        var controlsBg = Panel(levelHudRt, "ControlsBg", new Color(0f, 0f, 0f, 0.45f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(1920f, 42f));
        controlsBg.anchorMin = new Vector2(0f, 0f);
        controlsBg.anchorMax = new Vector2(1f, 0f);
        controlsBg.pivot = new Vector2(0.5f, 0f);
        controlsBg.anchoredPosition = Vector2.zero;
        controlsBg.sizeDelta = new Vector2(0f, 42f);
        var controlsText = Text(controlsBg, "ControlsText", "", 21, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1880f, 40f));
        Stretch((RectTransform)controlsText.transform);
        var eyeText = Text(levelHudRt, "BirdEyeText", "", 24, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(1400f, 70f));
        eyeText.color = new Color(0.9f, 0.8f, 1f);

        var intro = FindOrCreateUi(levelHudRt, "IntroPanel");
        Stretch(intro);
        GetOrAdd<Image>(intro.gameObject).color = DimColor;
        var introCard = Panel(intro, "Card", PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 660f));
        var introTitle = Text(introCard, "Title", "Bölüm", 46, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(1040f, 70f));
        introTitle.fontStyle = FontStyles.Bold;
        introTitle.color = new Color(1f, 0.85f, 0.3f);
        var introBody = Text(introCard, "Body", "", 28, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(1000f, 440f));
        var startBtn = MakeButton(introCard, "StartButton", "Başla (Enter)", new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(320f, 64f));

        Set(levelHud, "loader", p => p.objectReferenceValue = loader);
        Set(levelHud, "gameManager", p => p.objectReferenceValue = gm);
        Set(levelHud, "goal", p => p.objectReferenceValue = goal);
        Set(levelHud, "runner", p => p.objectReferenceValue = runner);
        Set(levelHud, "introPanel", p => p.objectReferenceValue = intro.gameObject);
        Set(levelHud, "introTitle", p => p.objectReferenceValue = introTitle);
        Set(levelHud, "introBody", p => p.objectReferenceValue = introBody);
        Set(levelHud, "introStartButton", p => p.objectReferenceValue = startBtn);
        Set(levelHud, "hintText", p => p.objectReferenceValue = hintText);
        Set(levelHud, "goalText", p => p.objectReferenceValue = goalText);
        Set(levelHud, "phaseText", p => p.objectReferenceValue = phaseText);
        Set(levelHud, "controlsText", p => p.objectReferenceValue = controlsText);

        var eye = GetOrAdd<BirdEyeView>(gm.gameObject);
        Set(eye, "gameManager", p => p.objectReferenceValue = gm);
        Set(eye, "infoText", p => p.objectReferenceValue = eyeText);

        var archHud = hud.Find("ArchitectHud");
        var cardsRt = FindOrCreateUi(archHud, "Kartlar");
        cardsRt.anchorMin = new Vector2(0f, 0f);
        cardsRt.anchorMax = new Vector2(1f, 0f);
        cardsRt.pivot = new Vector2(0.5f, 0f);
        cardsRt.anchoredPosition = new Vector2(-170f, 52f);
        cardsRt.sizeDelta = new Vector2(-380f, 150f);
        var layout = GetOrAdd<HorizontalLayoutGroup>(cardsRt.gameObject);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        var template = cardsRt.Find("KartSablonu");
        Button cardTemplate;
        if (template == null)
        {
            cardTemplate = MakeButton(cardsRt, "KartSablonu", "Kart", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 150f));
            var label = cardTemplate.GetComponentInChildren<TMP_Text>();
            label.fontSize = 19;
            label.alignment = TextAlignmentOptions.Top;
            var lrt = (RectTransform)label.transform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8f, 6f); lrt.offsetMax = new Vector2(-8f, -6f);
        }
        else cardTemplate = template.GetComponent<Button>();
        cardTemplate.gameObject.SetActive(false);
        var cards = GetOrAdd<MitigationCards>(cardsRt.gameObject);
        Set(cards, "placer", p => p.objectReferenceValue = placer);
        Set(cards, "budget", p => p.objectReferenceValue = budget);
        Set(cards, "cardTemplate", p => p.objectReferenceValue = cardTemplate);

        var resultRt = (RectTransform)result.transform;
        resultRt.sizeDelta = new Vector2(820f, 720f);
        var retry = resultRt.Find("RetryButton") as RectTransform;
        var restart = resultRt.Find("RestartButton") as RectTransform;
        if (resultRt.Find("Comparison") is RectTransform cmp) { cmp.anchoredPosition = new Vector2(0f, -185f); cmp.sizeDelta = new Vector2(760f, 170f); }
        if (resultRt.Find("Score") is RectTransform scr) scr.anchoredPosition = new Vector2(0f, -340f);
        if (resultRt.Find("Fact") is RectTransform fct) fct.anchoredPosition = new Vector2(0f, -460f);
        if (retry != null) { retry.anchoredPosition = new Vector2(-150f, 110f); retry.sizeDelta = new Vector2(280f, 60f); }
        if (restart != null) { restart.anchoredPosition = new Vector2(150f, 110f); restart.sizeDelta = new Vector2(280f, 60f); }
        var next = MakeButton(resultRt, "NextButton", "Sonraki bölüm", new Vector2(0.5f, 0f), new Vector2(150f, 30f), new Vector2(280f, 60f));
        var menu = MakeButton(resultRt, "MenuButton", "Ana menü", new Vector2(0.5f, 0f), new Vector2(-150f, 30f), new Vector2(280f, 60f));
        Set(result, "loader", p => p.objectReferenceValue = loader);
        Set(result, "nextButton", p => p.objectReferenceValue = next);
        Set(result, "menuButton", p => p.objectReferenceValue = menu);

        var pauseRt = FindOrCreateUi(hud, "PauseMenu");
        Stretch(pauseRt);
        var pause = GetOrAdd<PauseMenu>(pauseRt.gameObject);
        var pausePanel = FindOrCreateUi(pauseRt, "Panel");
        Stretch(pausePanel);
        GetOrAdd<Image>(pausePanel.gameObject).color = DimColor;
        var pauseCard = Panel(pausePanel, "Card", PanelColor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 560f));
        var pTitle = Text(pauseCard, "Title", "Duraklatıldı", 44, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(480f, 60f));
        pTitle.fontStyle = FontStyles.Bold;
        var bResume = MakeButton(pauseCard, "Resume", "Devam (Esc)", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(400f, 62f));
        var bSkip = MakeButton(pauseCard, "SkipBird", "Kuş aşamasını atla", new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(400f, 62f));
        var bRestart = MakeButton(pauseCard, "Restart", "Bölümü yeniden başlat", new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(400f, 62f));
        var bMenu = MakeButton(pauseCard, "Menu", "Ana menü", new Vector2(0.5f, 1f), new Vector2(0f, -370f), new Vector2(400f, 62f));
        var bQuit = MakeButton(pauseCard, "Quit", "Oyundan çık", new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(400f, 62f));
        Set(pause, "gameManager", p => p.objectReferenceValue = gm);
        Set(pause, "panel", p => p.objectReferenceValue = pausePanel.gameObject);
        Set(pause, "resumeButton", p => p.objectReferenceValue = bResume);
        Set(pause, "skipBirdButton", p => p.objectReferenceValue = bSkip);
        Set(pause, "restartButton", p => p.objectReferenceValue = bRestart);
        Set(pause, "menuButton", p => p.objectReferenceValue = bMenu);
        Set(pause, "quitButton", p => p.objectReferenceValue = bQuit);
        pausePanel.gameObject.SetActive(false);
        levelHudRt.SetSiblingIndex(hud.childCount - 2);
        pauseRt.SetAsLastSibling();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Kurulum] OK: oyun sahnesi kuruldu ve kaydedildi");
    }

    [MenuItem("Cam Tuzağı/Kurulum/3 Ana menü sahnesi")]
    public static void BuildMenuScene()
    {
        if (EditorSceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.33f, 0.55f, 0.75f);
        camGo.AddComponent<AudioListener>();

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = (RectTransform)canvasGo.transform;

        BuildMenuVideoBackground(root);

        var title = Text(root, "Baslik", "Cam Tuzağı", 110, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 150f));
        title.fontStyle = FontStyles.Bold;
        var sub = Text(root, "AltBaslik", "Kuşlar camı göremez. Önce kuş ol, sonra mimar.", 36, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1400f, 60f));
        sub.color = new Color(0.95f, 0.97f, 1f);

        var home = Panel(root, "Home", new Color(0f, 0f, 0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(520f, 400f));
        var play = MakeButton(home, "Oyna", "Oyna", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(420f, 80f));
        var help = MakeButton(home, "Yardim", "Nasıl oynanır", new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(420f, 80f));
        var quit = MakeButton(home, "Cik", "Çık", new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(420f, 80f));
        foreach (var bb in new[] { play, help, quit }) bb.GetComponentInChildren<TMP_Text>().fontSize = 38;

        var levelsPanel = Panel(root, "Bolumler", PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(1200f, 700f));
        var lTitle = Text(levelsPanel, "Baslik", "Bölüm seç", 44, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1100f, 60f));
        lTitle.fontStyle = FontStyles.Bold;
        var list = FindOrCreateUi(levelsPanel, "Liste");
        list.anchorMin = new Vector2(0.5f, 1f); list.anchorMax = new Vector2(0.5f, 1f);
        list.pivot = new Vector2(0.5f, 1f);
        list.anchoredPosition = new Vector2(0f, -90f);
        list.sizeDelta = new Vector2(1120f, 480f);
        var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 12f;
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        var levelTemplate = MakeButton(list, "BolumSablonu", "Bölüm", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1120f, 108f));
        levelTemplate.gameObject.AddComponent<LayoutElement>().preferredHeight = 108f;
        var ltLabel = levelTemplate.GetComponentInChildren<TMP_Text>();
        ltLabel.fontSize = 30;
        ltLabel.alignment = TextAlignmentOptions.Left;
        var ltRt = (RectTransform)ltLabel.transform;
        ltRt.offsetMin = new Vector2(24f, 6f); ltRt.offsetMax = new Vector2(-24f, -6f);
        levelTemplate.gameObject.SetActive(false);
        var back1 = MakeButton(levelsPanel, "Geri", "Geri", new Vector2(0.5f, 0f), new Vector2(-170f, 30f), new Vector2(300f, 64f));
        var reset = MakeButton(levelsPanel, "Sifirla", "İlerlemeyi sıfırla", new Vector2(0.5f, 0f), new Vector2(170f, 30f), new Vector2(300f, 64f));

        var helpPanel = Panel(root, "Yardim", PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(1300f, 720f));
        var hTitle = Text(helpPanel, "Baslik", "Nasıl oynanır", 44, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1200f, 60f));
        hTitle.fontStyle = FontStyles.Bold;
        Text(helpPanel, "Metin",
            "<b>1. Kuş modu</b>: Bir güvercinsin. Parlayan halkaya uç. W/S burun, A/D dönüş, Space kanat çırpma, Shift süzülme. " +
            "Yere konunca W/S/A/D ile yürür, Space ile zıplar, art arda iki Space ile havalanırsın. Q kuş gözü (UV), T yakındaki kişilerle konuşma (Kemal Bey yem verir; soruları doğru bilirsen +3, yanlışta −1 bütçe).\n\n" +
            "<b>2. Mimar modu</b>: Bütçeyle camlara önlem koy. Kartlardan (veya 1–6) önlem seç, sol tıkla yerleştir, sağ tıkla kaldır. Önlem tıklanan camın bütün cephesine konur (F: tek cam). " +
            "R risk haritasını açar: kırmızı camlar kuş için tehlikeli. Kamera: W/A/S/D kaydır, Boşluk/Ctrl yüksel/alçal, Q/E döndür, tekerlek yakınlaş.\n\n" +
            "<b>3. Simülasyon</b>: Yapay zekâ kuşları önce önlemsiz, sonra önlemli şehirde aynı yollardan uçar.\n\n" +
            "<b>Puan</b> = kurtarılan kuş × 100 − harcanan bütçe × 10 + kalan bütçe × 5. " +
            "Çarpmaları %50 azaltırsan 1, %75 ile 2, %90 ile 3 yıldız. Bir bölümü bitirince sonraki açılır.\n\nEsc: duraklat.",
            27, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(1200f, 520f));
        var back2 = MakeButton(helpPanel, "Geri", "Geri", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(300f, 64f));

        Text(root, "Surum", "Bilgisayar Grafiklerinin Temeli · 2026", 22, TextAlignmentOptions.Right, new Vector2(1f, 0f), new Vector2(-230f, 25f), new Vector2(420f, 40f));

        var mm = canvasGo.AddComponent<MainMenu>();
        Set(mm, "catalog", p => p.objectReferenceValue = catalog);
        Set(mm, "homePanel", p => p.objectReferenceValue = home.gameObject);
        Set(mm, "levelPanel", p => p.objectReferenceValue = levelsPanel.gameObject);
        Set(mm, "helpPanel", p => p.objectReferenceValue = helpPanel.gameObject);
        Set(mm, "levelList", p => p.objectReferenceValue = list);
        Set(mm, "levelButtonTemplate", p => p.objectReferenceValue = levelTemplate);
        Set(mm, "playButton", p => p.objectReferenceValue = play);
        Set(mm, "helpButton", p => p.objectReferenceValue = help);
        Set(mm, "quitButton", p => p.objectReferenceValue = quit);
        Set(mm, "resetProgressButton", p => p.objectReferenceValue = reset);
        Set(mm, "backButtons", p =>
        {
            p.arraySize = 2;
            p.GetArrayElementAtIndex(0).objectReferenceValue = back1;
            p.GetArrayElementAtIndex(1).objectReferenceValue = back2;
        });
        levelsPanel.gameObject.SetActive(false);
        helpPanel.gameObject.SetActive(false);

        EditorSceneManager.SaveScene(scene, MenuScenePath);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true)
        };

        EditorSceneManager.OpenScene(GameScenePath);
        Debug.Log("[Kurulum] OK: ana menü sahnesi kuruldu; Build Settings = MainMenu, CityBlock");
    }

    private static void Set(Object target, string field, System.Action<SerializedProperty> write)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"[Kurulum] {target.GetType().Name}.{field} bulunamadı"); return; }
        write(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T FindOrCreateRoot<T>(string name) where T : Component
    {
        var existing = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        return new GameObject(name).AddComponent<T>();
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static RectTransform FindOrCreateUi(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) return (RectTransform)t;
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static RectTransform Panel(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = FindOrCreateUi(parent, name);
        Place(rt, anchor, pos, size);
        var img = GetOrAdd<Image>(rt.gameObject);
        img.color = color;
        img.raycastTarget = color.a > 0.01f;
        return rt;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string text, float size, TextAlignmentOptions align,
        Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var rt = FindOrCreateUi(parent, name);
        Place(rt, anchor, pos, box);
        var t = GetOrAdd<TextMeshProUGUI>(rt.gameObject);
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    private static Button MakeButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = Panel(parent, name, ButtonColor, anchor, pos, size);
        var b = GetOrAdd<Button>(rt.gameObject);
        var colors = b.colors;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        b.colors = colors;
        var t = Text(rt, "Label", label, 28, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        var trt = (RectTransform)t.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        return b;
    }
}
