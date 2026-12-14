using CardGame.Core;

namespace CardGame.UI
{
    public partial class BattleScreen
    {
        private ChapterBattleWeaponView _weaponView;

        internal int CompanionLampTurns => _battle?.CompanionLampTurns ?? 0;

        internal void BindWeaponView(ChapterBattleWeaponView view)
        {
            _weaponView = view;
            _weaponView.Bind(this);
        }

        private void UpdateExplorationWeapon()
        {
            if (_weaponView) _weaponView.Present(_battle, CanInteract && _mode.kind == ModeKind.Idle);
        }

        internal void ShiftFerryLane(int lane)
        {
            if (!CanInteract || _mode.kind != ModeKind.Idle || !_battle.ShiftFerryLane(lane)) return;
            _battle.TakeEvents();
            _display = BattleSnapshot.Capture(_battle);
            RenderAllUnits();
            UpdateExplorationWeapon();
            Sound("select");
            Ui.SetLabel(_hintLabel, "引渡灯 · 该车道已换位");
        }
    }
}
