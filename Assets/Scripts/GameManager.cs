using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// Drives the full Courier Rush gameplay loop:
// pick up a package -> a delivery point appears -> deliver it -> score increases ->
// a new package appears. A countdown timer limits the session; when it runs out the
// game ends and can be restarted with R.
public class GameManager : MonoBehaviour
{
    [Header("World References")]
    [SerializeField] Transform player;
    [SerializeField] WorldSpawner worldSpawner;
    [SerializeField] GameObject package;        // pickup marker
    [SerializeField] GameObject deliveryPoint;  // dropoff marker
    [SerializeField] TargetArrow arrow;         // on-screen pointer toward current objective

    [Header("UI")]
    [SerializeField] Text timerText;
    [SerializeField] Text scoreText;
    [SerializeField] Text messageText;

    [Header("Audio")]
    [SerializeField] AudioSource musicSource;
    [SerializeField] AudioSource sfxSource;
    [SerializeField] AudioClip pickupClip;
    [SerializeField] AudioClip deliveryClip;

    [Header("Settings")]
    [SerializeField] float gameDuration = 60f;
    [SerializeField] float collectDistance = 1.5f;
    [SerializeField] float minSpawnDistance = 8f;

    float timeRemaining;
    int score;
    bool carryingPackage; // false = heading to package, true = heading to delivery point
    bool gameOver;

    void Start()
    {
        timeRemaining = gameDuration;
        score = 0;

        if (package != null) package.SetActive(false);
        if (deliveryPoint != null) deliveryPoint.SetActive(false);
        if (messageText != null) messageText.gameObject.SetActive(false);

        UpdateScoreUI();
        UpdateTimerUI();

        if (musicSource != null && musicSource.clip != null)
        {
            musicSource.loop = true;
            if (!musicSource.isPlaying) musicSource.Play();
        }

        // Let WorldSpawner populate the starting chunks before placing the first package.
        Invoke(nameof(BeginFirstPackage), 0.1f);
    }

    void BeginFirstPackage()
    {
        carryingPackage = false;
        SpawnAtRandomRoad(package, true);
        SetArrowTarget(package != null ? package.transform : null);
    }

    void Update()
    {
        if (gameOver)
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        timeRemaining -= Time.deltaTime;
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            UpdateTimerUI();
            EndGame();
            return;
        }
        UpdateTimerUI();

        if (player == null) return;

        if (!carryingPackage)
        {
            if (package != null && package.activeSelf)
            {
                if (Vector3.Distance(player.position, package.transform.position) < collectDistance)
                    PickUpPackage();
                else if (!IsChunkLoaded(package.transform.position))
                    SpawnAtRandomRoad(package, false);
            }
        }
        else
        {
            if (deliveryPoint != null && deliveryPoint.activeSelf)
            {
                if (Vector3.Distance(player.position, deliveryPoint.transform.position) < collectDistance)
                    CompleteDelivery();
                else if (!IsChunkLoaded(deliveryPoint.transform.position))
                    SpawnAtRandomRoad(deliveryPoint, false);
            }
        }
    }

    void PickUpPackage()
    {
        carryingPackage = true;
        if (package != null) package.SetActive(false);
        PlaySfx(pickupClip);

        SpawnAtRandomRoad(deliveryPoint, true);
        SetArrowTarget(deliveryPoint != null ? deliveryPoint.transform : null);
    }

    void CompleteDelivery()
    {
        score++;
        UpdateScoreUI();
        if (deliveryPoint != null) deliveryPoint.SetActive(false);
        PlaySfx(deliveryClip);

        carryingPackage = false;
        SpawnAtRandomRoad(package, true);
        SetArrowTarget(package != null ? package.transform : null);
    }

    void EndGame()
    {
        gameOver = true;
        if (package != null) package.SetActive(false);
        if (deliveryPoint != null) deliveryPoint.SetActive(false);
        if (arrow != null) arrow.gameObject.SetActive(false);

        if (messageText != null)
        {
            messageText.gameObject.SetActive(true);
            messageText.text = "TIME'S UP!\nDeliveries: " + score + "\n\nPress R to Restart";
        }
    }

    void PlaySfx(AudioClip clip)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip);
    }

    void SetArrowTarget(Transform t)
    {
        if (arrow != null) arrow.target = t;
    }

    bool IsChunkLoaded(Vector3 worldPos)
    {
        if (worldSpawner == null) return true;
        return worldSpawner.IsChunkActive(worldSpawner.WorldToGrid(worldPos));
    }

    // Places obj on a random road tile chosen from the currently active chunks.
    void SpawnAtRandomRoad(GameObject obj, bool ignoreDistance)
    {
        if (obj == null || worldSpawner == null) return;

        List<Vector3> candidates = new List<Vector3>();
        foreach (var kvp in worldSpawner.GetActiveChunks())
        {
            GameObject chunkObject = kvp.Value;
            if (chunkObject == null) continue;

            if (!ignoreDistance && player != null &&
                Vector3.Distance(player.position, chunkObject.transform.position) < minSpawnDistance)
                continue;

            Transform roadT = chunkObject.transform.Find("Road");
            Tilemap road = roadT != null ? roadT.GetComponent<Tilemap>() : null;
            if (road == null) continue;

            foreach (Vector3Int cell in road.cellBounds.allPositionsWithin)
            {
                if (road.HasTile(cell))
                    candidates.Add(road.GetCellCenterWorld(cell));
            }
        }

        if (candidates.Count == 0)
        {
            if (!ignoreDistance) SpawnAtRandomRoad(obj, true); // retry without the distance filter
            return;
        }

        obj.transform.position = candidates[Random.Range(0, candidates.Count)];
        obj.SetActive(true);
    }

    void UpdateTimerUI()
    {
        if (timerText != null) timerText.text = "Time: " + Mathf.CeilToInt(timeRemaining);
    }

    void UpdateScoreUI()
    {
        if (scoreText != null) scoreText.text = "Deliveries: " + score;
    }
}
