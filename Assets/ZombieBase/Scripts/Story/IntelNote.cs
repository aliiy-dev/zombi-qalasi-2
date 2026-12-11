using UnityEngine;

// Xaritaga yashirilgan maxfiy hujjat: [G] bilan o'qiladi, syujetni ochadi va mukofot beradi.
public class IntelNote : Interactable
{
    public int index;
    Transform paper;
    Light glow;

    void Start()
    {
        paper = Shapes.Make(PrimitiveType.Cube, transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.3f, 0.02f, 0.4f),
            GameAssets.Lit(new Color(0.9f, 0.85f, 0.7f), 0.4f)).transform;
        var lg = Shapes.Pivot(transform, new Vector3(0f, 1.3f, 0f));
        glow = lg.gameObject.AddComponent<Light>();
        glow.color = new Color(1f, 0.85f, 0.5f);
        glow.range = 4f;
        glow.intensity = 2f;
    }

    void Update()
    {
        if (paper == null) return;
        paper.localPosition = new Vector3(0f, 0.9f + Mathf.Sin(Time.time * 2f + index) * 0.05f, 0f);
        paper.Rotate(0f, 30f * Time.deltaTime, 0f);
        glow.intensity = 1.6f + Mathf.Sin(Time.time * 3f) * 0.5f;
    }

    public override string GetPrompt() => $"[{Controls.Interact}] Maxfiy hujjatni o'qish ({StoryManager.I.IntelFound + 1}/{StoryManager.IntelTotal})";

    public override void Interact()
    {
        StoryManager.I.ReadIntel(index);
        Destroy(gameObject);
    }
}
