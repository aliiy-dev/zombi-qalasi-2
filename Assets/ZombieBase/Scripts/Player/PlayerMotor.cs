using UnityEngine;

// Birinchi shaxs harakati: yurish, yugurish, sakrash, sichqoncha bilan qarash, qaytma (recoil), kamera silkinishi.
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    public Transform cam;
    public float walkSpeed = 5f;
    public float sprintSpeed = 8f;
    public float jumpHeight = 1.1f;
    public float gravity = -22f;

    public float TargetFov { get; set; } = 90f;
    public bool IsSprinting { get; private set; }
    public bool Grounded => cc.isGrounded;
    public bool Moving => HorizontalSpeed > 0.5f;
    public float HorizontalSpeed { get; private set; }
    public Vector3 LocalVelocity { get; private set; }
    public float Pitch => pitch;

    CharacterController cc;
    Camera camComp;
    float yaw, pitch, recoil, recoilSide, shake, verticalVel;

    float standHeight,eye,slideUntil;
    Vector3 normalCenter,slideDirection;
    int stance;
    // 0 — tik, 1 — o'tirgan, 2 — yotgan (tarmoqda boshqa o'yinchilarga yuboriladi)
    public int Stance => stance;
    public bool Spectating { get; private set; }
    public bool SpectateFree { get; private set; } = true;
    public string SpectateName { get; private set; } = "";
    int specIndex;
    void Awake()
    {
        cc = GetComponent<CharacterController>();
        camComp = cam.GetComponent<Camera>();
        yaw = transform.eulerAngles.y;standHeight=cc.height;normalCenter=cc.center;eye=cam.localPosition.y;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var gm = GameManager.I;
        bool active = GameManager.InputActive;
        var weapons = gm.Weapons;

        if (gm.LocalDead && gm.State == GameState.Playing && (OfflineMatch.Current != null || (NetGame.I != null && NetGame.I.Versus)))
        {
            UpdateSpectator(dt, gm);
            return;
        }
        if (Spectating)
        {
            Spectating = false;
            SpectateName = "";
            if (!cc.enabled) cc.enabled = true;
        }

        if (active)
        {
            Vector2 look = Controls.Look * Controls.MouseSensitivity * (camComp.fieldOfView / 90f);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        }

        recoil = Mathf.Lerp(recoil, 0f, dt * 7f);
        recoilSide = Mathf.Lerp(recoilSide, 0f, dt * 7f);
        shake = Mathf.MoveTowards(shake, 0f, dt * 1.5f);
        Vector3 s = shake > 0f ? Random.insideUnitSphere * shake * 2f : Vector3.zero;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cam.localRotation = Quaternion.Euler(pitch - recoil + s.x, recoilSide + s.y, s.z);

        bool frozen = (BombRound.Active != null && BombRound.Active.Frozen) || (BombRound.FireDefuse && BombRound.LocalUseHeld());
        // Sotib olish menyusi ochiq bo'lsa ham yurish mumkin (CS kabi)
        bool moving = (active || (BombRound.ShopOpen && gm.State == GameState.Playing && !gm.LocalDead)) && !frozen;
        Vector2 input = moving ? Controls.Move : Vector2.zero;
        IsSprinting = active && Controls.Held(Controls.Sprint) && input.y > 0.1f && !weapons.IsAiming;
        float speed = (IsSprinting ? sprintSpeed : walkSpeed) * gm.Perks.SpeedMult;
        if (weapons.Current != null) speed *= weapons.Current.def.moveMult;
        if (weapons.IsAiming) speed *= 0.6f;
        bool wantCrouch = active && Controls.Held(UnityEngine.InputSystem.Key.LeftCtrl);
        if (wantCrouch)
        {
            if (stance != 1 && IsSprinting && cc.isGrounded) { slideUntil = Time.time + 0.6f; slideDirection = transform.forward; }
            stance = 1;
        }
        else if (stance == 1) stance = 0;
        if(active && Controls.Pressed(UnityEngine.InputSystem.Key.N))stance=stance==2?0:2;
        if(stance==0 && cc.height<standHeight-0.05f && Physics.Raycast(transform.position+Vector3.up*cc.height,Vector3.up,standHeight-cc.height,Layers.WorldMask|Layers.BuildingMask))
            stance=1;
        float height=stance==0?standHeight:Mathf.Max(cc.radius*2,standHeight*(stance==1?0.68f:0.43f));
        cc.height=height;cc.center=normalCenter+Vector3.down*(standHeight-height)*0.5f;
        var cameraPos=cam.localPosition;cameraPos.y=Mathf.Lerp(cameraPos.y,eye-(standHeight-height),dt*14);cam.localPosition=cameraPos;
        if(stance>0)speed*=stance==1?0.65f:0.35f;
        Vector3 move = (transform.forward * input.y + transform.right * input.x) * speed;

        if(Time.time<slideUntil && active)move=slideDirection*sprintSpeed*1.25f;
        if (cc.isGrounded)
        {
            if (verticalVel < 0f) verticalVel = -2f;
            if (moving && Controls.Pressed(Controls.Jump)) verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVel += gravity * dt;
        cc.Move((move + Vector3.up * verticalVel) * dt);

        Vector3 v = cc.velocity;
        v.y = 0f;
        HorizontalSpeed = v.magnitude;
        LocalVelocity = transform.InverseTransformDirection(v);

        float fov = TargetFov * GameOptions.Fov / 75f;
        if(IsSprinting) fov+=6;
        camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, fov, dt * 12f);
    }

    void UpdateSpectator(float dt, GameManager gm)
    {
        if (!Spectating)
        {
            Spectating = true;
            SpectateFree = true;
            if (cc.enabled) cc.enabled = false;
            transform.position += Vector3.up * 2.5f;
        }
        Vector2 look = Controls.Look * Controls.MouseSensitivity;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, GameOptions.Fov, dt * 10f);

        var targets = new System.Collections.Generic.List<(Transform t, string name)>();
        if (OfflineMatch.Current != null)
        {
            foreach (var b in OfflineMatch.Current.Soldiers)
                if (b != null && b.Alive) targets.Add((b.transform, OfflineMatch.FFA ? (DeathMatch.Current != null ? DeathMatch.Current.NameOf(DeathMatch.Current.IdOf(b)) : b.name) : (b.Team == 0 ? "KO'K " : "QIZIL ") + b.name));
        }
        else if (NetGame.I != null)
        {
            foreach (var p in NetGame.I.Players)
                if (!p.Dead && p.avatar != null) targets.Add((p.avatar.transform, p.name));
        }

        if (Controls.AimPressed) SpectateFree = !SpectateFree;
        if (Controls.FirePressed && targets.Count > 0)
        {
            SpectateFree = false;
            specIndex = (specIndex + 1) % targets.Count;
        }

        if (!SpectateFree && targets.Count > 0)
        {
            specIndex = Mathf.Clamp(specIndex, 0, targets.Count - 1);
            var target = targets[specIndex];
            SpectateName = target.name;
            Vector3 desired = target.t.position + Vector3.up * 2.1f - cam.forward * 3.4f;
            transform.position = Vector3.Lerp(transform.position, desired, dt * 10f);
            return;
        }

        SpectateFree = true;
        SpectateName = "";
        Vector2 move = Controls.Move;
        float up = (Controls.Held(Controls.Jump) ? 1f : 0f) - (Controls.Held(UnityEngine.InputSystem.Key.LeftCtrl) ? 1f : 0f);
        float flySpeed = Controls.Held(Controls.Sprint) ? 22f : 11f;
        Vector3 dir = cam.forward * move.y + cam.right * move.x + Vector3.up * up;
        transform.position += dir * flySpeed * dt;
    }

    public void AddRecoil(float up, float side)
    {
        recoil = Mathf.Min(recoil + up, 12f);
        recoilSide += side;
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    public void SetLook(float newYaw, float newPitch)
    {
        yaw = newYaw;
        pitch = Mathf.Clamp(newPitch, -85f, 85f);
    }
}
