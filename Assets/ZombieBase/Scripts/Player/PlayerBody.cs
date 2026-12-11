using UnityEngine;
using UnityEngine.Rendering;

// "To'liq tana": pastga qaraganda oyoqlaringizni ko'rasiz, butun tanangiz yerga soya tashlaydi.
// Yuqori tana faqat soya uchun (kamera ichida ko'rinib qolmasligi uchun), oyoqlar esa ko'rinadi.
public class PlayerBody : MonoBehaviour
{
    PlayerMotor motor;
    Transform thighL, thighR, shinL, shinR, torso;
    float phase, lastStepSign;

    void Start()
    {
        motor = GetComponent<PlayerMotor>();
        var root = Shapes.Pivot(transform, new Vector3(0f, 0f, -0.06f), "Body");

        var pants = GameAssets.Lit(new Color(0.17f, 0.18f, 0.14f), 0f, 0.1f);
        var boots = GameAssets.Lit(new Color(0.06f, 0.05f, 0.05f), 0f, 0.35f);
        var shirt = GameAssets.Lit(new Color(0.2f, 0.23f, 0.16f), 0f, 0.1f);
        var skin = GameAssets.Skin(new Color(0.78f, 0.6f, 0.48f));
        var metal = GameAssets.Metal(new Color(0.1f, 0.1f, 0.1f));

        // Oyoqlar (ko'rinadi)
        thighL = Leg(root, -0.11f, pants, boots, out shinL);
        thighR = Leg(root, 0.11f, pants, boots, out shinR);
        Shapes.Make(PrimitiveType.Sphere, root, new Vector3(0f, 0.95f, 0f), new Vector3(0.4f, 0.22f, 0.24f), pants);
        Shapes.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 1.03f, 0f), new Vector3(0.4f, 0.025f, 0.25f), boots);

        // Yuqori tana (faqat soya)
        torso = Shapes.Pivot(root, new Vector3(0f, 1.02f, 0f), "Torso");
        var parts = new[]
        {
            Shapes.Make(PrimitiveType.Cube, torso, new Vector3(0f, 0.28f, 0f), new Vector3(0.42f, 0.55f, 0.24f), shirt),
            Shapes.Make(PrimitiveType.Sphere, torso, new Vector3(0f, 0.68f, 0.04f), Vector3.one * 0.24f, skin),
            Shapes.Limb(torso, new Vector3(-0.22f, 0.5f, 0f), new Vector3(-0.12f, 0.32f, 0.35f), 0.1f, shirt),
            Shapes.Limb(torso, new Vector3(-0.12f, 0.32f, 0.35f), new Vector3(0f, 0.38f, 0.55f), 0.08f, shirt),
            Shapes.Limb(torso, new Vector3(0.22f, 0.5f, 0f), new Vector3(0.18f, 0.28f, 0.28f), 0.1f, shirt),
            Shapes.Limb(torso, new Vector3(0.18f, 0.28f, 0.28f), new Vector3(0.06f, 0.33f, 0.4f), 0.08f, shirt),
            Shapes.Make(PrimitiveType.Cube, torso, new Vector3(0.04f, 0.38f, 0.55f), new Vector3(0.06f, 0.1f, 0.65f), metal),
        };
        foreach (var p in parts) p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    Transform Leg(Transform root, float x, Material pants, Material boots, out Transform shin)
    {
        var thigh = Shapes.Pivot(root, new Vector3(x, 0.92f, 0f), "Thigh");
        Shapes.Limb(thigh, Vector3.zero, new Vector3(0f, -0.45f, 0f), 0.16f, pants);
        shin = Shapes.Pivot(thigh, new Vector3(0f, -0.45f, 0f), "Shin");
        Shapes.Limb(shin, Vector3.zero, new Vector3(0f, -0.4f, 0f), 0.13f, pants);
        Shapes.Make(PrimitiveType.Cube, shin, new Vector3(0f, -0.42f, 0.05f), new Vector3(0.12f, 0.1f, 0.26f), boots);
        return thigh;
    }

    void Update()
    {
        if (motor == null || thighL == null) return;
        Vector3 lv = motor.LocalVelocity;
        float speed = motor.HorizontalSpeed;
        float amount = Mathf.Clamp01(speed / 4f);
        phase += Time.deltaTime * (3f + speed * 1.6f);

        float dirSign = lv.z < -0.3f ? -1f : 1f;
        float strafe = Mathf.Abs(lv.z) < 0.5f ? Mathf.Clamp(lv.x / 5f, -1f, 1f) : 0f;
        float swing = Mathf.Sin(phase) * 35f * amount;

        if (!motor.Grounded)
        {
            thighL.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            thighR.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            shinL.localRotation = Quaternion.Euler(50f, 0f, 0f);
            shinR.localRotation = Quaternion.Euler(20f, 0f, 0f);
        }
        else
        {
            thighL.localRotation = Quaternion.Euler(-swing * dirSign * (1f - Mathf.Abs(strafe)), 0f, swing * strafe * 0.6f);
            thighR.localRotation = Quaternion.Euler(swing * dirSign * (1f - Mathf.Abs(strafe)), 0f, -swing * strafe * 0.6f);
            shinL.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(phase + 1f)) * 45f * amount, 0f, 0f);
            shinR.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Sin(phase + 1f)) * 45f * amount, 0f, 0f);
        }

        // Tananing yuqori qismi kameraga ergashadi (soyada nishonga olish ko'rinadi)
        torso.localRotation = Quaternion.Euler(Mathf.Clamp(motor.Pitch, -40f, 40f) * 0.5f, 0f, 0f);

        // Qadam tovushi
        float sign = Mathf.Sign(Mathf.Sin(phase));
        if (motor.Grounded && speed > 1f && sign != lastStepSign)
            Sfx.Play2D(Sound.Step, motor.IsSprinting ? 0.6f : 0.4f, Random.Range(0.8f, 1.2f));
        lastStepSign = sign;
    }
}
