using UnityEngine;

// Yadro yonidagi radio: 10-raunddan keyin evakuatsiya vertolyotini chaqiradi (g'alaba yo'li).
public class ExfilRadio : Interactable
{
    public override string GetPrompt()
    {
        var rm = RoundManager.I;
        if (rm.ExfilActive) return $"Vertolyot kelmoqda: {Mathf.CeilToInt(rm.ExfilTimeLeft)} s — qizil tutunga boring!";
        if (rm.Round < RoundManager.ExfilMinRound) return $"Radio: evakuatsiya {RoundManager.ExfilMinRound}-raunddan keyin mumkin";
        if (rm.InCombat) return "Radio: raund tugashini kuting";
        return $"[{Controls.Interact}] EVAKUATSIYANI CHAQIRISH — 90 soniya chidab, qo'nish maydoniga yeting (G'ALABA!)";
    }

    public override void Interact()
    {
        if (!RoundManager.I.CanStartExfil) return;
        RoundManager.I.StartExfil();
    }
}
