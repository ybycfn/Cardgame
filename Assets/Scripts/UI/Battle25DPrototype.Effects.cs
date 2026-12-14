using CardGame.Core;
using UnityEngine;
using static CardGame.UI.Battle25DStage;

namespace CardGame.UI
{
    public sealed partial class Battle25DPrototype
    {
        private void ClearQueuedEffects()
        {
            StopAllCoroutines();
            _stage.ClearEffects();
            foreach (Transform child in _floatingHud)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private void ShowHit(Ev battleEvent, int lane)
        {
            bool blocked = battleEvent.t == "shieldPop";
            Color color = blocked ? Ice : Impact;
            PlaySound(blocked ? "Shield" : "Hit");
            Vector3 point = HeroPoint((Side)battleEvent.I("side"), lane);
            if (_pieces.TryGetValue(battleEvent.I("uid"), out PieceView hit))
            {
                point = hit.Visual.Cell.Center;
                StartCoroutine(_stage.FlashHit(hit.Visual, color));
            }

            StartCoroutine(_stage.Burst(point, color, 8, .26f));
            if (!blocked) StartCoroutine(_stage.ImpactSlash(point));
            StartCoroutine(FloatingFeedback(point, blocked ? "圣盾" : $"-{battleEvent.I("amount")}", color));
        }

    }
}
