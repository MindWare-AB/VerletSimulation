namespace VerletEditor
{
    // Help > Keys and Mouse: fönstret som beskriver tangentkombinationerna.
    public partial class EditorForm
    {
        private ShortcutsDialog? _shortcuts;

        /// <summary>Visar fönstret, eller tar fram det om det redan är öppet. Editorn går att använda under tiden.</summary>
        private void ShowShortcuts()
        {
            if (_shortcuts is { IsDisposed: false })
            {
                _shortcuts.Activate();
                return;
            }
            _shortcuts = new ShortcutsDialog { StartPosition = FormStartPosition.Manual };
            // CenterParent gäller bara fönster som öppnas med ShowDialog, så det centreras här, inom skärmen.
            var area = Screen.FromControl(this).WorkingArea;
            _shortcuts.Location = new Point(
                Math.Clamp(Left + (Width - _shortcuts.Width) / 2, area.Left, Math.Max(area.Left, area.Right - _shortcuts.Width)),
                Math.Clamp(Top + (Height - _shortcuts.Height) / 2, area.Top, Math.Max(area.Top, area.Bottom - _shortcuts.Height)));
            _shortcuts.Show(this);
        }
    }
}
