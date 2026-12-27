using AmphetamineNet.Services;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace AmphetamineNet.Views;

/// <summary>Expose a single-choice button to native accessibility without changing the button's
/// keyboard or pointer behavior. The view model owns the selection, including rejected actions.</summary>
internal sealed class ChoiceButton : Button
{
    private bool _selected;
    protected override Type StyleKeyOverride => typeof(Button);

    internal void SetSelection(bool selected)
    {
        AutomationProperties.SetItemStatus(this, selected ? Localization.T("theme.selected") : "");
        if (_selected != selected)
        {
            _selected = selected;
            (ControlAutomationPeer.FromElement(this) as ChoicePeer)?.SelectionChanged(selected);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ChoicePeer(this);

    private sealed class ChoicePeer(ChoiceButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public bool IsSelected => ((ChoiceButton)Owner)._selected;
        public ISelectionProvider? SelectionContainer => null;
        public void AddToSelection() => Select();
        public void RemoveFromSelection()
        {
            if (IsSelected)
            {
                throw new InvalidOperationException("A choice is required.");
            }
        }

        public void Select()
        {
            if (!IsSelected)
            {
                Invoke();
            }
        }

        internal void SelectionChanged(bool selected) =>
            RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !selected, selected);
    }
}
