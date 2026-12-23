using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Оживляет стартовую сцену персонажами Hodaart. Бармен стоит за стойкой,
/// а гости появляются у входа по одному с интервалом: приходят (Walking)
/// к свободному стулу, стоят (Idle/Greeting/Dance) и уходят из зала.
/// Точки берутся из мировых габаритов стойки, стульев и пола — сцена не правится.
/// </summary>
public sealed class MenuGuests : MonoBehaviour
{
    private const string GuestsResource = "Guests/";
    private const string DefaultBartender = "Character07";
    private const float SpawnIntervalMin = 4f;
    private const float SpawnIntervalMax = 7f;

    private static MenuGuests instance;
    private GameObject bartender;
    private string bartenderPrefab;
    private Vector3 bartenderPos;

    private enum State { Hidden, WalkIn, Stay, Leave }

    private sealed class Guest
    {
        public GameObject Go;
        public Animator Animator;
        public string IdleState;
        public State State;
        public int Spot = -1;
        public Vector3 StoolSpot;
        public float Timer;
    }

    private readonly List<Guest> guests = new List<Guest>();

    private Vector3[] stoolSpots;
    private Vector3 counterCenter;
    private Vector3 entrance;
    private bool[] spotBusy;
    private float scale = 1f;
    private float floorY;
    private float spawnTimer;
    private bool ready;

    public static void Populate()
    {
        if (FindFirstObjectByType<MenuGuests>() != null)
        {
            return;
        }
        new GameObject("MenuGuests").AddComponent<MenuGuests>();
    }

    /// <summary>Меняет персонажа за стойкой на выбранного в меню (префаб из Resources/Guests).</summary>
    public static void SetBartender(string prefabName)
    {
        if (instance == null || string.IsNullOrEmpty(prefabName))
        {
            return;
        }

        instance.bartenderPrefab = prefabName;
        if (instance.ready)
        {
            instance.ApplyBartender();
        }
    }

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Start()
    {
        StartCoroutine(Build());
    }

    private IEnumerator Build()
    {
        // подождать кадр, чтобы все рендереры сцены были готовы
        yield return null;

        Renderer counterBody = FindDeep("Counter_Body");
        Renderer floor = FindDeep("Floor_Bed");
        if (counterBody == null || floor == null)
        {
            Debug.LogWarning("MenuGuests: не нашёл стойку или пол — гости не расставлены.");
            yield break;
        }

        counterCenter = counterBody.bounds.center;
        scale = counterBody.transform.lossyScale.y;

        // стулья у стойки: Seat-меш каждого Stool_*
        var spots = new List<Vector3>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name.StartsWith("Stool_") && r.name.EndsWith("_Seat"))
            {
                spots.Add(new Vector3(r.bounds.center.x, 0f, r.bounds.center.z));
            }
        }
        spots.Sort((a, b) => a.x.CompareTo(b.x));
        stoolSpots = spots.ToArray();
        spotBusy = new bool[stoolSpots.Length];
        if (stoolSpots.Length == 0)
        {
            Debug.LogWarning("MenuGuests: не нашёл стульев Stool_*_Seat.");
            yield break;
        }

        Bounds fb = floor.bounds;
        floorY = fb.max.y;
        // вход в зал: от линии стульев в сторону центра пола (сторона зала)
        Vector3 stoolMean = Vector3.zero;
        foreach (Vector3 s in stoolSpots) stoolMean += s;
        stoolMean /= stoolSpots.Length;
        float hallSign = Mathf.Sign(fb.center.z - counterCenter.z);
        if (hallSign == 0f) hallSign = 1f;
        float margin = 1.2f * scale;
        entrance = new Vector3(
            Mathf.Clamp(counterCenter.x, fb.min.x + margin, fb.max.x - margin),
            floorY,
            Mathf.Clamp(stoolMean.z + hallSign * 3.2f * scale, fb.min.z + margin, fb.max.z - margin));

        bartenderPos = new Vector3(counterCenter.x, floorY, counterBody.bounds.max.z - 0.9f * scale);
        if (string.IsNullOrEmpty(bartenderPrefab))
        {
            int index = Mathf.Clamp(MenuSession.Appearance, 0, MenuCatalog.Characters.Length - 1);
            bartenderPrefab = MenuCatalog.Characters[index].Prefab;
        }

        ApplyBartender();

        // все гости создаются спрятанными и выходят по очереди
        string[] prefabs = { "Character01", "Character02", "Character03", "Character04", "Character05", "Character06" };
        string[] idles = { "Idle", "Greeting", "Dance 1", "Idle", "Idle", "Greeting" };
        for (int i = 0; i < prefabs.Length; i++)
        {
            Guest g = Spawn(prefabs[i], entrance, "Walking", false, idles[i]);
            if (g == null)
            {
                continue;
            }
            g.Go.transform.localScale = Vector3.one * scale;
            g.State = State.Hidden;
            g.Go.SetActive(false);
            guests.Add(g);
        }
        spawnTimer = 1.5f;
        ready = true;
    }

    private void ApplyBartender()
    {
        if (Resources.Load<GameObject>(GuestsResource + bartenderPrefab) == null)
        {
            bartenderPrefab = DefaultBartender;
        }

        if (bartender != null)
        {
            if (bartender.name.StartsWith(bartenderPrefab))
            {
                return;
            }

            Destroy(bartender);
            bartender = null;
        }

        Guest g = Spawn(bartenderPrefab, bartenderPos, "Idle", true, null);
        bartender = g != null ? g.Go : null;
    }

    private int FreeSpot()
    {
        for (int i = 0; i < spotBusy.Length; i++)
        {
            if (!spotBusy[i])
            {
                return i;
            }
        }
        return -1;
    }

    private Guest Spawn(string prefabName, Vector3 position, string state, bool faceCounter, string idleState)
    {
        GameObject prefab = Resources.Load<GameObject>(GuestsResource + prefabName);
        if (prefab == null)
        {
            Debug.LogWarning("MenuGuests: префаб не найден — " + prefabName);
            return null;
        }

        GameObject go = Instantiate(prefab, position, Quaternion.identity, transform);
        go.name = prefabName;

        Animator animator = go.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.Play(state);
        }

        var g = new Guest { Go = go, Animator = animator, IdleState = idleState ?? "Idle" };
        if (faceCounter)
        {
            Vector3 dir = counterCenter - position;
            dir.y = 0f;
            go.transform.rotation = Quaternion.LookRotation(dir);
        }
        return g;
    }

    private void Update()
    {
        if (!ready)
        {
            return;
        }

        // постепенный приход гостей: раз в 4–7 секунд у входа появляется следующий
        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = Random.Range(SpawnIntervalMin, SpawnIntervalMax);
            TrySpawnNext();
        }

        for (int i = 0; i < guests.Count; i++)
        {
            Guest g = guests[i];
            if (g == null)
            {
                continue;
            }

            switch (g.State)
            {
                case State.WalkIn:
                    MoveTowards(g, g.StoolSpot, 1.1f);
                    if (Arrived(g.Go.transform.position, g.StoolSpot))
                    {
                        g.Go.transform.rotation = Quaternion.LookRotation(counterCenter - g.StoolSpot);
                        if (g.Animator != null) g.Animator.Play(g.IdleState);
                        g.Timer = Random.Range(8f, 15f);
                        g.State = State.Stay;
                    }
                    break;

                case State.Stay:
                    g.Timer -= Time.deltaTime;
                    if (g.Timer <= 0f)
                    {
                        ReleaseSpot(g.Spot);
                        g.Spot = -1;
                        if (g.Animator != null) g.Animator.Play("Walking");
                        g.State = State.Leave;
                    }
                    break;

                case State.Leave:
                    MoveTowards(g, entrance, 1.2f);
                    if (Arrived(g.Go.transform.position, entrance))
                    {
                        g.Go.SetActive(false);
                        g.State = State.Hidden;
                    }
                    break;
            }
        }
    }

    private void TrySpawnNext()
    {
        int spot = FreeSpot();
        if (spot < 0)
        {
            return;
        }
        for (int i = 0; i < guests.Count; i++)
        {
            Guest g = guests[i];
            if (g.State != State.Hidden)
            {
                continue;
            }
            spotBusy[spot] = true;
            g.Spot = spot;

            // точка чуть перед стулом, со стороны зала
            Vector3 away = stoolSpots[spot] - counterCenter;
            away.y = 0f;
            away.Normalize();
            Vector3 stool = stoolSpots[spot] + away * 0.45f * scale;
            stool.y = floorY;
            g.StoolSpot = stool;

            Vector3 p = entrance;
            p.x += Random.Range(-1.0f, 1.0f) * scale;
            g.Go.transform.position = p;
            g.Go.SetActive(true);
            if (g.Animator != null) g.Animator.Play("Walking");
            g.State = State.WalkIn;
            return;
        }
    }

    private void MoveTowards(Guest g, Vector3 target, float speed)
    {
        Vector3 p = g.Go.transform.position;
        Vector3 dir = target - p;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist > 0.001f)
        {
            dir /= dist;
            p += dir * Mathf.Min(speed * Time.deltaTime, dist);
            g.Go.transform.position = p;
            g.Go.transform.rotation = Quaternion.LookRotation(dir);
        }
    }

    private static bool Arrived(Vector3 position, Vector3 target)
    {
        Vector3 d = position - target;
        return Mathf.Abs(d.x) < 0.02f && Mathf.Abs(d.z) < 0.02f;
    }

    private void ReleaseSpot(int spot)
    {
        if (spot >= 0 && spot < spotBusy.Length)
        {
            spotBusy[spot] = false;
        }
    }

    private static Renderer FindDeep(string name)
    {
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name == name)
            {
                return r;
            }
        }
        return null;
    }
}
