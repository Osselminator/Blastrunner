using UnityEngine;
using System.Collections.Generic;

public class CloudSpawner : MonoBehaviour
{
    [Header("Cloud Ring")]
    public GameObject cloudPrefab;
    public int cloudCount = 10;
    public float cloudMinRadius = 50f;
    public float cloudMaxRadius = 70f;
    public float cloudMinHeight = 10f;
    public float cloudMaxHeight = 40f;
    public float cloudMinScale = 1f;
    public float cloudMaxScale = 3f;

    private List<GameObject> _spawnedClouds = new List<GameObject>();

    public void SpawnClouds(Vector3 center)
    {
        ClearClouds();
        if (cloudPrefab == null || cloudCount <= 0) return;

        float angleStep = 360f / cloudCount;

        for (int i = 0; i < cloudCount; i++)
        {
            float angle = i * angleStep;
            float radius = Random.Range(cloudMinRadius, cloudMaxRadius);
            float height = Random.Range(cloudMinHeight, cloudMaxHeight);
            float scale  = Random.Range(cloudMinScale, cloudMaxScale);

            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Sin(rad) * radius, height, Mathf.Cos(rad) * radius);

            // Face inward toward center with a bit of random yaw for variety
            Vector3 toCenter = (new Vector3(center.x, pos.y, center.z) - pos).normalized;
            Quaternion inward = Quaternion.LookRotation(toCenter, Vector3.up);
            Quaternion rotation = inward * Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f);

            GameObject cloud = Instantiate(cloudPrefab, pos, rotation, transform);
            cloud.transform.localScale = Vector3.one * scale;

            foreach (Collider col in cloud.GetComponentsInChildren<Collider>())
                col.enabled = false;

            _spawnedClouds.Add(cloud);
        }
    }

    public void ClearClouds()
    {
        foreach (GameObject cloud in _spawnedClouds)
            if (cloud != null) Destroy(cloud);
        _spawnedClouds.Clear();
    }
}
