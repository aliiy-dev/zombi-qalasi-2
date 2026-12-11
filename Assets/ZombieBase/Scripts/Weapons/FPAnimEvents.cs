using UnityEngine;

// Infima animatsiyalaridagi voqealar (animation events) qabul qiluvchisi.
// Asl Infima kodi olib tashlangan, shuning uchun voqealar shu yerda qabul qilinadi (aks holda "no receiver" xatosi).
public class FPAnimEvents : MonoBehaviour
{
    public static event System.Action EjectCasing;

    void OnEjectCasing() => EjectCasing?.Invoke();
    void OnAmmunitionFill(int amount = 0) { }
    void OnSetActiveKnife(int active) { }
    void OnGrenade() { }
    void OnSetActiveMagazine(int active) { }
    void OnAnimationEndedBolt() { }
    void OnAnimationEndedReload() { }
    void OnAnimationEndedGrenadeThrow() { }
    void OnAnimationEndedMelee() { }
    void OnAnimationEndedInspect() { }
    void OnAnimationEndedHolster() { }
    void OnSlideBack(int back) { }
}
