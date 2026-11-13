using UnityEngine;

public class EntryPoint : MonoBehaviour
{
    [SerializeField] private Explosion _explosionPrefab;
    [SerializeField] private EnemySpawner _enemySpawner;
    [SerializeField] private UpgradeWindowView _upgradeWindowView;

    private void Awake()
    {
        Time.timeScale = 1;
        G.Init(_enemySpawner, _explosionPrefab);
        if (_upgradeWindowView != null)
        {
            _upgradeWindowView.gameObject.SetActive(false);
        }
        RunDirector run = gameObject.AddComponent<RunDirector>();
        run.Initialize(_enemySpawner);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            RunDirector.RestartCurrentScene();
        }
    }
}
