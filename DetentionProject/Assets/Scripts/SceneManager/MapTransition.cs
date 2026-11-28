using UnityEngine;

public class MapTransition : MonoBehaviour
{
    [SerializeField] private int spawnPoint;
    [SerializeField] private Loader.Scene _mapToGo;

    private bool isLoading;

    public Loader.Scene Destination => _mapToGo;

    /// <summary>Corrige para onde a passagem leva (usado pelo SceneRules em saídas copiadas de outra cena).</summary>
    public void Retarget(Loader.Scene destination, int spawn)
    {
        _mapToGo = destination;
        spawnPoint = spawn;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Verifica se o objeto que colidiu tem a tag "Player"
        if (isLoading || !collision.CompareTag("Player")) return;

        if (_mapToGo == Loader.Scene.TestScene)
        {
            // Saída antiga que levava para a cena de testes.
            GameUI.Instance.ShowMessage("O portão principal da escola está trancado.");
            return;
        }

        if (!ProgressLock.CanPass(gameObject)) return;

        isLoading = true;
        ProgressionManager.SetPendingSpawn(spawnPoint);
        Loader.Load(_mapToGo);
    }
}
