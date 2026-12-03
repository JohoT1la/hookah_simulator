using UnityEngine;

/// <summary>
/// Мастер на подиуме для экрана создания персонажа: капсульная фигура,
/// которая медленно поворачивается, пока игрок выбирает внешность.
/// </summary>
public sealed class MenuCharacterPreview : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private Transform _figure;
    private Transform _stand;
    private Renderer _uniform;
    private Renderer _apron;
    private Renderer _skin;
    private Material _uniformMaterial;
    private Material _apronMaterial;
    private Material _skinMaterial;
    private float _time;
    private bool _visible;

    public void Build()
    {
        transform.localPosition = new Vector3(-1.35f, 0f, 0.6f);
        transform.localRotation = Quaternion.identity;

        _stand = new GameObject("Stand").transform;        _stand.SetParent(transform, false);

        GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedestal.name = "Pedestal";
        pedestal.transform.SetParent(_stand, false);
        pedestal.transform.localScale = new Vector3(0.78f, 0.05f, 0.78f);
        pedestal.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        Destroy(pedestal.GetComponent<Collider>());
        Paint(pedestal, new Color(0.09f, 0.09f, 0.10f), 0.4f);

        GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "PedestalRim";
        rim.transform.SetParent(_stand, false);
        rim.transform.localScale = new Vector3(0.84f, 0.02f, 0.84f);
        rim.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        Destroy(rim.GetComponent<Collider>());
        Paint(rim, new Color(0.95f, 0.66f, 0.33f), 0.6f);

        _figure = new GameObject("Figure").transform;
        _figure.SetParent(transform, false);
        _figure.localPosition = new Vector3(0f, 0.1f, 0f);

        GameObject body = Part(PrimitiveType.Capsule, "Body", new Vector3(0f, 1.15f, 0f), new Vector3(0.36f, 0.42f, 0.26f));
        _uniform = body.GetComponent<Renderer>();
        _uniformMaterial = body.GetComponent<Renderer>().sharedMaterial;

        GameObject apron = Part(PrimitiveType.Cube, "Apron", new Vector3(0f, 0.98f, -0.15f), new Vector3(0.32f, 0.46f, 0.06f));
        _apron = apron.GetComponent<Renderer>();
        _apronMaterial = apron.GetComponent<Renderer>().sharedMaterial;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Part(PrimitiveType.Capsule, "Leg", new Vector3(side * 0.12f, 0.42f, 0f), new Vector3(0.12f, 0.32f, 0.12f));
            Part(PrimitiveType.Capsule, "Arm", new Vector3(side * 0.28f, 1.18f, 0f), new Vector3(0.1f, 0.28f, 0.1f));
        }

        GameObject head = Part(PrimitiveType.Sphere, "Head", new Vector3(0f, 1.66f, 0f), new Vector3(0.24f, 0.26f, 0.24f));
        _skin = head.GetComponent<Renderer>();
        _skinMaterial = head.GetComponent<Renderer>().sharedMaterial;

        SetVisible(false);
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_stand != null)
        {
            _stand.gameObject.SetActive(visible);
        }

        if (_figure != null)
        {
            _figure.gameObject.SetActive(visible);
        }
    }

    public void SetPreset(CharacterPreset preset)
    {
        if (preset == null)
        {
            return;
        }

        SetColor(_uniformMaterial, preset.Uniform);
        SetColor(_apronMaterial, preset.Apron);
        SetColor(_skinMaterial, preset.Skin);
    }

    public void SetAccent(Color color)
    {
        // Огонёк подиума повторяет акцент заведения.
        Transform rim = transform.Find("Stand/PedestalRim");
        if (rim != null && rim.TryGetComponent(out Renderer renderer))
        {
            SetColor(renderer.sharedMaterial, color);
        }
    }

    private void Update()
    {
        if (!_visible || _figure == null)
        {
            return;
        }

        _time += Time.unscaledDeltaTime;
        float sway = Mathf.Sin(_time * 0.5f) * 22f;
        _figure.localRotation = Quaternion.Euler(0f, sway, 0f);
        _figure.localPosition = new Vector3(0f, 0.1f + Mathf.Sin(_time * 1.3f) * 0.012f, 0f);
    }

    private GameObject Part(PrimitiveType type, string name, Vector3 position, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(_figure, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Destroy(part.GetComponent<Collider>());
        Material material = new Material(FindLitShader()) { name = name + "_Mat" };
        SetColor(material, Color.white);
        if (material.HasProperty(SmoothnessId))
        {
            material.SetFloat(SmoothnessId, 0.15f);
        }

        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private void Paint(GameObject target, Color color, float smoothness)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        Material material = new Material(FindLitShader()) { name = target.name + "_Mat" };
        SetColor(material, color);
        if (material.HasProperty(SmoothnessId))
        {
            material.SetFloat(SmoothnessId, smoothness);
        }

        renderer.sharedMaterial = material;
    }

    private static Shader FindLitShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        return shader != null ? shader : Shader.Find("Standard");
    }

    private static void SetColor(Material material, Color color)
    {
        if (material == null)
        {
            return;
        }

        if (material.HasProperty(BaseColorId))
        {
            material.SetColor(BaseColorId, color);
        }

        if (material.HasProperty(ColorId))
        {
            material.SetColor(ColorId, color);
        }
    }
}
