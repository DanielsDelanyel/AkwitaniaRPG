using UnityEngine;

// WYJSCIE Z OBOZU DO BIEGU (brama, sciezka w glab lasu).
// Gracz wchodzi w trigger -> postac wraca do stanu poczatkowego (poziom 1, ekwipunek
// startowy) i laduje sie scena biegu, w ktorej RunManager stawia pierwsza komnate.
//
// Ustawienie: obiekt z BoxCollider2D (Is Trigger) w scenie obozu + ten skrypt.
[RequireComponent(typeof(Collider2D))]
public class RunStartGate : MonoBehaviour
{
    [Tooltip("Scena biegu, dokladnie jak w Build Settings.")]
    public string runScene = "Bieg_Las";

    private bool used;

    void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (used || !other.CompareTag("Player")) return;
        if (LocationManager.instance == null || LocationManager.instance.IsTransitioning) return;
        if (DialogueManager.instance != null && DialogueManager.instance.IsDialogueOpen) return;

        used = true;

        if (RunTracker.instance != null) RunTracker.instance.BeginRun();
        else Debug.LogWarning("RunStartGate: brak RunTracker w Bootstrap - postac nie zostanie zresetowana.");

        LocationManager.instance.GoTo(runScene, "");
    }

    void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return;
        Gizmos.color = new Color(0.5f, 0.2f, 0.8f, 0.35f);
        Gizmos.DrawCube(col.bounds.center, col.bounds.size);
    }
}
