using UnityEngine;

/// <summary>
/// Показывает выбранного в меню персонажа в свободной левой части экрана:
/// модель из Resources/Guests ставится перед камерой на подиум с Idle-анимацией.
/// </summary>
public sealed class MenuCharacterPreview : MonoBehaviour
{
    private const string ResourceFolder = "Guests/";
    private const string DefaultPrefab = "Character01";
    private const float CameraDistance = 3.0f;
    private const float CharacterHeight = 2.0f;

    private static readonly Vector3 StageLocalPosition = new Vector3(-1.6f, -0.95f, CameraDistance);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private static MenuCharacterPreview _instance;

    private Transform _content;
    private Transform _figure;
    private GameObject _model;
    private string _prefabName;
    private float _time;

    public static void Show(string prefabName)
    {
        if (_instance == null)
        {
            Ensure();
        }

        if (_instance == null)
        {
            return;
        }

        _instance._content.gameObject.SetActive(true);
        _instance.SetModel(prefabName);
    }

    public static void Hide()
    {
        if (_instance != null && _instance._content != null)
        {
            _instance._content.gameObject.SetActive(false);
        }
    }

    private static void Ensure()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            camera = FindFirstObjectByType<Camera>();
        }

        if (camera == null)
        {
            Debug.LogWarning("MenuCharacterPreview: в сцене нет камеры — предпросмотр не создан.");
            return;
        }

        GameObject root = new GameObject("MenuCharacterPreview");
        root.transform.SetParent(camera.transform, false);
        root.transform.localPosition = StageLocalPosition;
        root.transform.localRotation = Quaternion.identity;
        _instance = root.AddComponent<MenuCharacterPreview>();
        _instance.Build();
    }

    private void Build()
    {
        _content = new GameObject("Content").transform;
        _content.SetParent(transform, false);

        BuildPedestal();
        BuildLights();

        _figure = new GameObject("Figure").transform;
        _figure.SetParent(_content, false);

        _content.gameObject.SetActive(false);
    }

    private void BuildPedestal()
    {
        GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedestal.name = "Pedestal";
        pedestal.transform.SetParent(_content, false);
        pedestal.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        pedestal.transform.localScale = new Vector3(0.62f, 0.02f, 0.62f);
        Destroy(pedestal.GetComponent<Collider>());
        Paint(pedestal, new Color(0.08f, 0.075f, 0.07f), 0.35f);

        GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "PedestalRim";
        rim.transform.SetParent(_content, false);
        rim.transform.localPosition = new Vector3(0f, 0.01f, 0f);
        rim.transform.localScale = new Vector3(0.66f, 0.008f, 0.66f);
        Destroy(rim.GetComponent<Collider>());
        Paint(rim, new Color(0.72f, 0.55f, 0.34f), 0.6f);
    }

    private void BuildLights()
    {
        AddLight("KeyLight", new Vector3(-0.9f, 1.5f, -1.5f), new Color(1f, 0.84f, 0.66f), 3.2f, 6f);
        AddLight("FillLight", new Vector3(1.1f, 1.1f, -1.0f), new Color(0.78f, 0.84f, 1f), 1.1f, 6f);
        AddLight("RimLight", new Vector3(0.7f, 1.4f, 1.3f), new Color(1f, 0.68f, 0.42f), 1.6f, 5f);
    }

    private void AddLight(string name, Vector3 position, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(_content, false);
        go.transform.localPosition = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    private void SetModel(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName) || prefabName == _prefabName && _model != null)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>(ResourceFolder + prefabName);
        if (prefab == null)
        {
            prefabName = DefaultPrefab;
            prefab = Resources.Load<GameObject>(ResourceFolder + prefabName);
            if (prefab == null)
            {
                return;
            }
        }

        if (_model != null)
        {
            Destroy(_model);
            _model = null;
        }

        _prefabName = prefabName;
        _model = Instantiate(prefab, _figure, false);
        _model.name = prefabName;
        _model.transform.localPosition = Vector3.zero;
        // персонажи смотрят вдоль +Z, а камера — вдоль -Z дочернего пространства
        _model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Bounds bounds = MeasureBounds(_model);
        if (bounds.size.y > 0.0001f)
        {
            float scale = CharacterHeight / bounds.size.y;
            _model.transform.localScale = Vector3.one * scale;
            bounds = MeasureBounds(_model);
        }

        // ставим ступни на подиум (local y = 0 внутри _content)
        Vector3 min = _content.InverseTransformPoint(bounds.min);
        _model.transform.localPosition = new Vector3(0f, -min.y, 0f);

        Animator animator = _model.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (animator.HasState(0, Animator.StringToHash("Idle")))
            {
                animator.Play("Idle");
            }
        }
    }

    private static Bounds MeasureBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(root.transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private void Update()
    {
        if (_figure == null || _model == null)
        {
            return;
        }

        _time += Time.unscaledDeltaTime;
        float sway = Mathf.Sin(_time * 0.5f) * 14f;
        _figure.localRotation = Quaternion.Euler(0f, sway, 0f);
    }

    private void Paint(GameObject target, Color color, float smoothness)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material material = new Material(shader) { name = target.name + "_Mat" };
        if (material.HasProperty(BaseColorId))
        {
            material.SetColor(BaseColorId, color);
        }

        if (material.HasProperty(ColorId))
        {
            material.SetColor(ColorId, color);
        }

        if (material.HasProperty(SmoothnessId))
        {
            material.SetFloat(SmoothnessId, smoothness);
        }

        renderer.sharedMaterial = material;
    }
}
