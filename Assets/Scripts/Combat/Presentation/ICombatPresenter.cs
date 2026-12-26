using System;
using System.Collections.Generic;
using DG.Tweening;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Passive health bar view contract driven by CombatPresentationDirector.
    /// </summary>
    public interface ICombatHealthBarView
    {
        Tween CreateHPTween(int toHP, int maxHP, float duration);
        void SetHP(int hp, int maxHP);
        void SetStatusIcons(IReadOnlyList<StatusIconSnapshot> icons, bool showIcons);
        void Refresh();
    }

    /// <summary>
    /// Passive combat UI view contract driven by CombatPresentationDirector.
    /// </summary>
    public interface ICombatPresentationView
    {
        ICombatHealthBarView HealthBarFor(CombatCharacter character);
        void AddLog(string line);
        void ShowDefeatedVisual(CombatCharacter character);
        void RemoveHealthBar(CombatCharacter character);
    }

    /// <summary>
    /// Presents a completed SkillExecutionReport (animations, SFX, HP tweens, logs, deaths).
    /// </summary>
    public interface ICombatPresenter
    {
        void Present(SkillExecutionReport report, Action onUiBatchOpen = null);
    }

    /// <summary>
    /// Headless presenter for EditMode tests or contexts without an animation queue.
    /// Finalizes defeats synchronously and performs no animations.
    /// </summary>
    public sealed class ImmediatePresenter : ICombatPresenter
    {
        private readonly Action<CombatCharacter, bool> _finalizeDefeat;
        private readonly ICombatPresentationView _view;

        public ImmediatePresenter(Action<CombatCharacter, bool> finalizeDefeat, ICombatPresentationView view = null)
        {
            _finalizeDefeat = finalizeDefeat;
            _view = view;
        }

        public void Present(SkillExecutionReport report, Action onUiBatchOpen = null)
        {
            onUiBatchOpen?.Invoke();
            if (report == null) return;

            var defeats = report.CollectAllDefeats();
            foreach (var defeat in defeats)
            {
                _finalizeDefeat?.Invoke(defeat.Target, defeat.WasCritical);
                _view?.ShowDefeatedVisual(defeat.Target);
                _view?.HealthBarFor(defeat.Target)?.Refresh();
            }

            var destroyed = report.CollectAllDestroyed();
            foreach (var evt in destroyed)
            {
                _view?.RemoveHealthBar(evt.Target);
            }
        }
    }
}

