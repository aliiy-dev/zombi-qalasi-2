using UnityEngine;

// O'yinchi qarab turgan narsa bilan ishlash: [G] sotib olish, ta'mirlash, kuchaytirish.
public class PlayerInteractor : MonoBehaviour
{
    public Transform cam;
    public float range = 3.2f;
    public string Prompt { get; private set; }

    void Update()
    {
        Prompt = null;
        if (!GameManager.InputActive) return;

        int mask = ~((1 << Layers.Player) | (1 << Layers.IgnoreRaycast) | (1 << Layers.Zombie));
        Interactable target = null;
        if (Physics.Raycast(cam.position, cam.forward, out var hit, range, mask, QueryTriggerInteraction.Collide))
            target = hit.collider.GetComponentInParent<Interactable>();

        // Juda yaqin turganda nur obyekt ustidan o'tib ketishi mumkin — atrofdan eng yaqinini qidiramiz
        if (target == null)
        {
            float best = float.MaxValue;
            Vector3 fwd = Shapes.Flat(cam.forward);
            foreach (var col in Physics.OverlapSphere(transform.position + Vector3.up, 1.9f, mask, QueryTriggerInteraction.Collide))
            {
                var it = col.GetComponentInParent<Interactable>();
                if (it == null) continue;
                Vector3 to = col.ClosestPoint(cam.position) - cam.position;
                if (Vector3.Dot(Shapes.Flat(to), fwd) < 0.35f) continue;
                if (to.sqrMagnitude < best)
                {
                    best = to.sqrMagnitude;
                    target = it;
                }
            }
        }
        if (target == null) return;
        Prompt = target.GetPrompt();
        if (Prompt != null && Controls.Pressed(Controls.Interact)) target.Interact();
    }
}

public abstract class Interactable : MonoBehaviour
{
    public abstract string GetPrompt();
    public abstract void Interact();
}
