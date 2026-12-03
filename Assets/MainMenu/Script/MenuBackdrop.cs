using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Фон главного меню: собранный из примитивов лаунж. Графика живёт отдельно от
/// интерфейса — когда появится арт-локация, достаточно заменить этот объект,
/// UI-код не меняется.
/// </summary>
public sealed class MenuBackdrop : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

    private Transform _barRoot;
    private Transform _peopleRoot;
    private Transform _smokeRoot;
    private Camera _camera;
    private MenuPalette _palette;
    private readonly List<Material> _ownedMaterials = new List<Material>();
    private readonly List<Walker> _walkers = new List<Walker>();
    private readonly List<Smoke> _smokes = new List<Smoke>();
    private readonly List<Recolorable> _recolorables = new List<Recolorable>();
    private readonly List<Light> _lampLights = new List<Light>();
    private Light _keyLight;
    private Light _fillLight;
    private float _time;

    private enum PaletteRole
    {
        None,
        Wall,
        Floor,
        Counter,
        Accent
    }

    private sealed class Recolorable
    {
        public Material Material;
        public PaletteRole Role;
        public float Shade;
        public bool Emissive;
        public Color Current;
        public Color Target;
    }

    private sealed class Walker
    {
        public Transform Body;
        public Vector3[] Points;
        public float Speed;
        public float Progress;
        public float BobPhase;
    }

    private sealed class Smoke
    {
        public ParticleSystem System;
        public float Phase;
    }

    public Camera Camera => _camera;

    public void Build(MenuPalette palette, bool withPeople = true)
    {
        _palette = palette;
        BuildEnvironment();
        BuildBar();
        BuildLights();
        if (withPeople)
        {
            BuildWalkers();
        }

        BuildSmoke();
        BuildCamera();
    }

    public void Recolor(MenuPalette palette)
    {
        _palette = palette;
        for (int i = 0; i < _recolorables.Count; i++)
        {
            Recolorable item = _recolorables[i];
            item.Target = Darken(RoleColor(palette, item.Role), item.Shade);
        }

        if (_keyLight != null)
        {
            _keyLight.color = palette.lamp;
        }

        if (_fillLight != null)
        {
            _fillLight.color = Color.Lerp(palette.wall, Color.white, 0.5f);
        }

        for (int i = 0; i < _lampLights.Count; i++)
        {
            _lampLights[i].color = palette.lamp;
        }

        if (_camera != null)
        {
            _camera.backgroundColor = Color.Lerp(palette.wall, Color.black, 0.45f);
        }
    }

    private static Color RoleColor(MenuPalette palette, PaletteRole role)
    {
        switch (role)
        {
            case PaletteRole.Wall: return palette.wall;
            case PaletteRole.Floor: return palette.floor;
            case PaletteRole.Counter: return palette.counter;
            case PaletteRole.Accent: return palette.accent;
            default: return Color.white;
        }
    }

    // ---------------------------------------------------------------- сцена

    private void BuildEnvironment()
    {
        Transform root = NewChild(transform, "Room");

        GameObject floor = Primitive(PrimitiveType.Cube, "Floor", root);
        floor.transform.localScale = new Vector3(22f, 0.2f, 20f);
        floor.transform.localPosition = new Vector3(0f, -0.1f, 1f);
        Paint(floor, _palette.floor, 0.25f, 0.05f, false, false, PaletteRole.Floor);

        GameObject back = Primitive(PrimitiveType.Cube, "BackWall", root);
        back.transform.localScale = new Vector3(22f, 6f, 0.3f);
        back.transform.localPosition = new Vector3(0f, 3f, 6.5f);
        Paint(back, _palette.wall, 0.3f, 0f, false, false, PaletteRole.Wall);

        GameObject sideL = Primitive(PrimitiveType.Cube, "SideWallL", root);
        sideL.transform.localScale = new Vector3(0.3f, 6f, 20f);
        sideL.transform.localPosition = new Vector3(-9.5f, 3f, 1f);
        Paint(sideL, Darken(_palette.wall, 0.72f), 0.2f, 0f, false, false, PaletteRole.Wall, 0.72f);

        GameObject sideR = Primitive(PrimitiveType.Cube, "SideWallR", root);
        sideR.transform.localScale = new Vector3(0.3f, 6f, 20f);
        sideR.transform.localPosition = new Vector3(9.5f, 3f, 1f);
        Paint(sideR, Darken(_palette.wall, 0.72f), 0.2f, 0f, false, false, PaletteRole.Wall, 0.72f);

        GameObject ceiling = Primitive(PrimitiveType.Cube, "Ceiling", root);
        ceiling.transform.localScale = new Vector3(22f, 0.25f, 20f);
        ceiling.transform.localPosition = new Vector3(0f, 4.4f, 1f);
        Paint(ceiling, Darken(_palette.wall, 0.45f), 0.1f, 0f, false, false, PaletteRole.Wall, 0.45f);

        // Неоновая полоса-вывеска за стойкой: единственное яркое пятно в кадре.
        GameObject sign = Primitive(PrimitiveType.Cube, "Sign", root);
        sign.transform.localScale = new Vector3(4.6f, 0.9f, 0.12f);
        sign.transform.localPosition = new Vector3(-2.6f, 3.5f, 6.2f);
        Paint(sign, _palette.accent, 0.2f, 0f, true, false, PaletteRole.Accent);

        GameObject signGlow = Primitive(PrimitiveType.Cube, "SignGlow", root);
        signGlow.transform.localScale = new Vector3(5.4f, 1.5f, 0.06f);
        signGlow.transform.localPosition = new Vector3(-2.6f, 3.5f, 6.28f);
        Paint(signGlow, new Color(_palette.accent.r, _palette.accent.g, _palette.accent.b, 0.35f), 0f, 0f, false, true);

        // Стеллажи с банками за стойкой.
        for (int shelf = 0; shelf < 3; shelf++)
        {
            GameObject board = Primitive(PrimitiveType.Cube, "Shelf" + shelf, root);
            board.transform.localScale = new Vector3(5.2f, 0.08f, 0.5f);
            board.transform.localPosition = new Vector3(3.2f, 1.95f + shelf * 0.6f, 6.0f);
            Paint(board, Darken(_palette.counter, 0.8f), 0.35f, 0.1f, false, false, PaletteRole.Counter, 0.8f);

            for (int jar = 0; jar < 11; jar++)
            {
                GameObject can = Primitive(PrimitiveType.Cylinder, "Jar", root);
                can.transform.localScale = new Vector3(0.11f, 0.12f, 0.11f);
                can.transform.localPosition = new Vector3(0.95f + jar * 0.44f, 2.1f + shelf * 0.6f, 6.0f);
                Color tone = Color.Lerp(_palette.accent, _palette.lamp, (jar + shelf) % 4 / 3f);
                Paint(can, tone, 0.5f, 0.15f);
            }
        }

        // Трубы под потолком, как на фотографиях залов.
        for (int pipe = 0; pipe < 3; pipe++)
        {
            GameObject tube = Primitive(PrimitiveType.Cylinder, "Pipe", root);
            tube.transform.localScale = new Vector3(0.16f, 9f, 0.16f);
            tube.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tube.transform.localPosition = new Vector3(0f, 4.05f, -2f + pipe * 2.6f);
            Paint(tube, new Color(0.16f, 0.16f, 0.17f), 0.2f, 0.6f);
        }
    }

    private void BuildBar()
    {
        _barRoot = NewChild(transform, "Bar");

        GameObject counter = Primitive(PrimitiveType.Cube, "CounterTop", _barRoot);
        counter.transform.localScale = new Vector3(13f, 0.16f, 1.1f);
        counter.transform.localPosition = new Vector3(0f, 1.12f, 4.3f);
        Paint(counter, _palette.counter, 0.55f, 0.2f, false, false, PaletteRole.Counter);
        // Низ стойки темнее верха: столешница ловит свет ламп.
        GameObject counterBody = Primitive(PrimitiveType.Cube, "CounterBody", _barRoot);
        counterBody.transform.localScale = new Vector3(13f, 1.1f, 0.95f);
        counterBody.transform.localPosition = new Vector3(0f, 0.55f, 4.3f);
        Paint(counterBody, Darken(_palette.counter, 0.55f), 0.2f, 0.05f, false, false, PaletteRole.Counter, 0.55f);

        GameObject foot = Primitive(PrimitiveType.Cube, "CounterFoot", _barRoot);
        foot.transform.localScale = new Vector3(13.2f, 0.1f, 1.2f);
        foot.transform.localPosition = new Vector3(0f, 0.06f, 4.3f);
        Paint(foot, Darken(_palette.counter, 0.8f), 0.3f, 0.3f, false, false, PaletteRole.Counter, 0.8f);

        // Барные стулья вдоль стойки.
        for (int i = 0; i < 5; i++)
        {
            float x = -4.4f + i * 2.2f;
            CreateStool(new Vector3(x, 0f, 3.05f));
            CreateHookah(new Vector3(x + 0.4f, 1.2f, 4.5f), i);
        }

        // Стойка с кальянами за спиной.
        for (int i = 0; i < 6; i++)
        {
            GameObject shelfHookah = Primitive(PrimitiveType.Cylinder, "BackHookah", _barRoot);
            shelfHookah.transform.localScale = new Vector3(0.09f, 0.34f, 0.09f);
            shelfHookah.transform.localPosition = new Vector3(5.3f + i * 0.22f, 1.55f, 6.1f);
            Paint(shelfHookah, new Color(0.72f, 0.78f, 0.8f), 0.85f, 0.2f, false, true);
        }
    }

    private void CreateStool(Vector3 position)
    {
        Transform stool = NewChild(_barRoot, "Stool");

        GameObject seat = Primitive(PrimitiveType.Cylinder, "Seat", stool);
        seat.transform.localScale = new Vector3(0.36f, 0.07f, 0.36f);
        seat.transform.localPosition = position + new Vector3(0f, 0.78f, 0f);
        Paint(seat, Darken(_palette.counter, 0.7f), 0.3f, 0.05f, false, false, PaletteRole.Counter, 0.7f);

        GameObject leg = Primitive(PrimitiveType.Cylinder, "Leg", stool);
        leg.transform.localScale = new Vector3(0.05f, 0.39f, 0.05f);
        leg.transform.localPosition = position + new Vector3(0f, 0.39f, 0f);
        Paint(leg, new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.8f);

        // Сидящий гость — капсула, пока нет моделей людей.
        GameObject body = Primitive(PrimitiveType.Capsule, "Guest", stool);
        body.transform.localScale = new Vector3(0.42f, 0.62f, 0.42f);
        body.transform.localPosition = position + new Vector3(0f, 1.15f, -0.05f);
        Paint(body, Color.Lerp(_palette.counter, _palette.wall, 0.4f), 0.1f, 0f, false, false, PaletteRole.Wall, 0.9f);

        GameObject head = Primitive(PrimitiveType.Sphere, "Head", stool);
        head.transform.localScale = new Vector3(0.3f, 0.32f, 0.3f);
        head.transform.localPosition = position + new Vector3(0f, 1.62f, -0.02f);
        Paint(head, new Color(0.82f, 0.68f, 0.55f), 0.1f, 0f);
    }

    private void CreateHookah(Vector3 position, int index)
    {
        Transform hookah = NewChild(_barRoot, "Hookah");

        GameObject basePart = Primitive(PrimitiveType.Cylinder, "Base", hookah);
        basePart.transform.localScale = new Vector3(0.09f, 0.07f, 0.09f);
        basePart.transform.localPosition = position;
        Paint(basePart, new Color(0.55f, 0.52f, 0.45f), 0.6f, 0.85f);

        GameObject shaft = Primitive(PrimitiveType.Cylinder, "Shaft", hookah);
        shaft.transform.localScale = new Vector3(0.03f, 0.26f, 0.03f);
        shaft.transform.localPosition = position + new Vector3(0f, 0.3f, 0f);
        Paint(shaft, new Color(0.62f, 0.6f, 0.56f), 0.7f, 0.9f);

        GameObject bowl = Primitive(PrimitiveType.Cylinder, "Bowl", hookah);
        bowl.transform.localScale = new Vector3(0.07f, 0.05f, 0.07f);
        bowl.transform.localPosition = position + new Vector3(0f, 0.58f, 0f);
        Color bowlTone = Color.Lerp(_palette.accent, new Color(0.6f, 0.3f, 0.2f), index / 5f);
        Paint(bowl, bowlTone, 0.35f, 0.1f);
    }

    private void BuildLights()
    {
        Transform root = NewChild(transform, "Lights");

        GameObject key = new GameObject("KeyLight");
        key.transform.SetParent(root, false);
        key.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
        _keyLight = key.AddComponent<Light>();
        _keyLight.type = LightType.Directional;
        _keyLight.color = _palette.lamp;
        _keyLight.intensity = 0.55f;
        _keyLight.shadows = LightShadows.Soft;
        _keyLight.shadowStrength = 0.55f;

        GameObject fillObject = new GameObject("FillLight");
        fillObject.transform.SetParent(root, false);
        fillObject.transform.localPosition = new Vector3(0f, 3.2f, 2.4f);
        _fillLight = fillObject.AddComponent<Light>();
        _fillLight.type = LightType.Point;
        _fillLight.color = Color.Lerp(_palette.wall, Color.white, 0.5f);
        _fillLight.intensity = 1.6f;
        _fillLight.range = 16f;
        _fillLight.shadows = LightShadows.None;

        // Лампы над стойкой.
        for (int i = 0; i < 4; i++)
        {
            GameObject lamp = new GameObject("Lamp");
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(-4.5f + i * 3f, 3.3f, 3.6f);
            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = _palette.lamp;
            light.intensity = 1.7f;
            light.range = 6.5f;
            light.shadows = LightShadows.None;
            _lampLights.Add(light);

            GameObject shade = Primitive(PrimitiveType.Cylinder, "Shade", root);
            shade.transform.localScale = new Vector3(0.12f, 0.22f, 0.12f);
            shade.transform.localPosition = new Vector3(-4.5f + i * 3f, 3.42f, 3.6f);
            Paint(shade, Darken(_palette.counter, 0.6f), 0.4f, 0.5f);
        }
    }

    private void BuildWalkers()
    {
        _peopleRoot = NewChild(transform, "People");

        Vector3[][] routes =
        {
            new[]
            {
                new Vector3(-6.4f, 0f, -1.4f), new Vector3(-6.4f, 0f, 2.2f),
                new Vector3(5.6f, 0f, 2.2f), new Vector3(5.6f, 0f, -1.4f)
            },
            new[]
            {
                new Vector3(6.2f, 0f, -2.4f), new Vector3(-5.8f, 0f, -2.4f),
                new Vector3(-5.8f, 0f, -0.6f), new Vector3(6.2f, 0f, -0.6f)
            },
            new[]
            {
                new Vector3(-1.8f, 0f, -1.0f), new Vector3(-1.8f, 0f, 2.4f),
                new Vector3(1.8f, 0f, 2.4f), new Vector3(1.8f, 0f, -1.0f)
            }
        };

        for (int i = 0; i < routes.Length; i++)
        {
            GameObject visitor = new GameObject("Visitor" + i);
            visitor.transform.SetParent(_peopleRoot, false);
            visitor.transform.localPosition = routes[i][0];

            GameObject body = Primitive(PrimitiveType.Capsule, "Body", visitor.transform);
            body.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Paint(body, Color.Lerp(_palette.accent, _palette.counter, 0.35f + i * 0.15f), 0.1f, 0f);

            GameObject head = Primitive(PrimitiveType.Sphere, "Head", visitor.transform);
            head.transform.localScale = new Vector3(0.28f, 0.3f, 0.28f);
            head.transform.localPosition = new Vector3(0f, 1.58f, 0f);
            Paint(head, new Color(0.84f, 0.7f, 0.58f), 0.1f, 0f);

            _walkers.Add(new Walker
            {
                Body = visitor.transform,
                Points = routes[i],
                Speed = 0.65f + i * 0.18f,
                Progress = i * 0.33f,
                BobPhase = i * 1.7f
            });
        }
    }

    private void BuildSmoke()
    {
        _smokeRoot = NewChild(transform, "Smoke");

        for (int i = 0; i < 5; i++)
        {
            GameObject emitter = new GameObject("Smoke" + i);
            emitter.transform.SetParent(_smokeRoot, false);
            emitter.transform.localPosition = new Vector3(-4.0f + i * 2.2f, 1.85f, 4.5f);

            ParticleSystem system = emitter.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.duration = 6f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.32f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 1f, 1f, 0.1f), new Color(1f, 1f, 1f, 0.03f));
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.012f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 7f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule colorOver = system.colorOverLifetime;
            colorOver.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colorOver.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.SizeOverLifetimeModule sizeOver = system.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 2.2f));

            ParticleSystemRenderer renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.material = CreateParticleMaterial();

            _smokes.Add(new Smoke { System = system, Phase = i * 0.8f });
        }
    }

    private Material CreateParticleMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        Material material = new Material(shader) { name = "MenuSmoke" };
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.95f, 0.35f));
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        _ownedMaterials.Add(material);
        return material;
    }

    private void BuildCamera()
    {
        GameObject cameraObject = new GameObject("MenuCamera");
        cameraObject.transform.SetParent(transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1.85f, -5.4f);
        cameraObject.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
        _camera = cameraObject.AddComponent<Camera>();
        _camera.fieldOfView = 52f;
        _camera.nearClipPlane = 0.1f;
        _camera.farClipPlane = 70f;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.Lerp(_palette.wall, Color.black, 0.45f);
        _camera.allowHDR = true;
        _camera.tag = "MainCamera";

        cameraObject.AddComponent<AudioListener>();
    }

    // ------------------------------------------------------------- движение

    private void Update()
    {
        _time += Time.unscaledDeltaTime;

        for (int i = 0; i < _recolorables.Count; i++)
        {
            Recolorable item = _recolorables[i];
            if (item.Material == null)
            {
                continue;
            }

            item.Current = Color.Lerp(item.Current, item.Target, Time.unscaledDeltaTime * 3.5f);
            SetColor(item.Material, item.Current);
            if (item.Emissive)
            {
                item.Material.SetColor("_EmissionColor", item.Current * 2.4f);
            }
        }

        if (_camera != null)
        {
            float sway = Mathf.Sin(_time * 0.12f);
            float rise = Mathf.Sin(_time * 0.07f + 1.1f);
            _camera.transform.localPosition = new Vector3(sway * 0.85f, 1.82f + rise * 0.12f, -5.4f + Mathf.Cos(_time * 0.09f) * 0.3f);
            _camera.transform.localRotation = Quaternion.Euler(4f + rise * 1.2f, sway * 2.2f, 0f);
        }

        for (int i = 0; i < _walkers.Count; i++)
        {
            Walker walker = _walkers[i];
            if (walker.Body == null)
            {
                continue;
            }

            walker.Progress += Time.unscaledDeltaTime * walker.Speed / 10f;
            if (walker.Progress >= 1f)
            {
                walker.Progress -= 1f;
            }

            Vector3 point = SampleRoute(walker.Points, walker.Progress, out Vector3 direction);
            float bob = Mathf.Abs(Mathf.Sin(_time * 5.2f + walker.BobPhase)) * 0.045f;
            walker.Body.localPosition = point + new Vector3(0f, bob, 0f);
            if (direction.sqrMagnitude > 0.0001f)
            {
                walker.Body.localRotation = Quaternion.Slerp(walker.Body.localRotation,
                    Quaternion.LookRotation(direction, Vector3.up), Time.unscaledDeltaTime * 3f);
            }
        }

        for (int i = 0; i < _smokes.Count; i++)
        {
            ParticleSystem system = _smokes[i].System;
            if (system != null)
            {
                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTime = 5f + Mathf.PerlinNoise(_time * 0.2f, _smokes[i].Phase) * 6f;
            }
        }
    }

    private static Vector3 SampleRoute(Vector3[] points, float progress, out Vector3 direction)
    {
        int count = points.Length;
        float scaled = progress * count;
        int index = Mathf.FloorToInt(scaled) % count;
        int next = (index + 1) % count;
        direction = (points[next] - points[index]).normalized;
        return Vector3.Lerp(points[index], points[next], scaled - Mathf.Floor(scaled));
    }

    // ------------------------------------------------------------ утилиты

    private GameObject Primitive(PrimitiveType type, string name, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        Collider collider = go.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        return go;
    }

    private void Paint(GameObject target, Color color, float smoothness, float metallic, bool emissive = false, bool transparent = false,
                       PaletteRole role = PaletteRole.None, float shade = 1f)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null)
        {
            return;
        }

        Material material = new Material(FindLitShader()) { name = target.name + "_Mat" };
        SetColor(material, color);
        if (material.HasProperty(SmoothnessId))
        {
            material.SetFloat(SmoothnessId, smoothness);
        }

        if (material.HasProperty(MetallicId))
        {
            material.SetFloat(MetallicId, metallic);
        }

        if (emissive || transparent)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * (emissive ? 2.4f : 1f));
            if (transparent && material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
            }
        }

        renderer.sharedMaterial = material;
        _ownedMaterials.Add(material);

        if (role != PaletteRole.None)
        {
            _recolorables.Add(new Recolorable
            {
                Material = material,
                Role = role,
                Shade = shade,
                Emissive = emissive,
                Current = color,
                Target = color
            });
        }
    }

    private static Shader FindLitShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        return shader != null ? shader : Shader.Find("Standard");
    }

    private static void SetColor(Material material, Color color)
    {
        if (material.HasProperty(BaseColorId))
        {
            material.SetColor(BaseColorId, color);
        }

        if (material.HasProperty(ColorId))
        {
            material.SetColor(ColorId, color);
        }
    }

    private static Transform NewChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Color Darken(Color color, float factor)
    {
        return new Color(color.r * factor, color.g * factor, color.b * factor, color.a);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _ownedMaterials.Count; i++)
        {
            if (_ownedMaterials[i] != null)
            {
                Destroy(_ownedMaterials[i]);
            }
        }

        _ownedMaterials.Clear();
    }
}
