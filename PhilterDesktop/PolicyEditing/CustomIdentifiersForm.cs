/*
 * Copyright 2026 Philterd, LLC
 *
 * Modified 2026: Added "Replace with" (STATIC_REPLACE) UI support for Custom Identifiers.
 *   - CustomIdentifiersForm: Added "Replace With" ListView column and deep-cloned Identifier.Strategies.
 *   - CustomIdentifierForm: Added _replaceWith TextBox to read/write IdentifierFilterStrategy (Strategy = "STATIC_REPLACE").
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using Phileas.Policy.Filters;
using Phileas.Policy.Filters.Strategies;

namespace PhilterDesktop.PolicyEditing
{
    /// <summary>
    /// Lists and edits custom regex identifiers (Phileas <see cref="Identifier"/>).
    /// </summary>
    internal sealed class CustomIdentifiersForm : Form
    {
        private readonly List<Identifier> _items;
        private readonly ListView _list = new()
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false
        };
        private static readonly Size ButtonSize = new(90, 34);

        private readonly Button _add = new() { Text = "Add…", Size = ButtonSize };
        private readonly Button _edit = new() { Text = "Edit…", Size = ButtonSize, Enabled = false };
        private readonly Button _remove = new() { Text = "Remove", Size = ButtonSize, Enabled = false };
        private readonly Button _ok = new() { Text = "OK", DialogResult = DialogResult.OK, Size = ButtonSize };
        private readonly Button _cancel = new() { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = ButtonSize };

        public List<Identifier> Identifiers => _items;

        public CustomIdentifiersForm(IEnumerable<Identifier> existing)
        {
            _items = existing.Select(Clone).ToList();

            Text = "Custom Identifiers";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 340);
            MinimumSize = new Size(460, 300);
            AcceptButton = _ok;
            CancelButton = _cancel;

            // Column widths aren't scaled with the form, so scale them here.
            _list.Columns.Add("Classification", LogicalToDeviceUnits(160));
            _list.Columns.Add("Pattern", LogicalToDeviceUnits(240));
            _list.Columns.Add("Replace With", LogicalToDeviceUnits(170));

            BuildLayout();
            RefreshList();

            _list.SelectedIndexChanged += (_, _) => UpdateButtons();
            _add.Click += OnAdd;
            _edit.Click += OnEdit;
            _remove.Click += OnRemove;

            ModernTheme.Apply(this);
            ModernTheme.MakePrimary(_ok);
        }

        private void BuildLayout()
        {
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.TopDown, Width = 112, Padding = new Padding(8) };
            buttons.Controls.AddRange(new Control[] { _add, _edit, _remove });

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 58, Padding = new Padding(8) };
            bottom.Controls.AddRange(new Control[] { _cancel, _ok });

            var listPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            listPanel.Controls.Add(_list);

            Controls.Add(listPanel);
            Controls.Add(buttons);
            Controls.Add(bottom);
        }

        private void RefreshList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (Identifier id in _items)
            {
                var item = new ListViewItem(id.Classification ?? string.Empty);
                item.SubItems.Add(id.Pattern ?? string.Empty);

                string replacement = string.Empty;
                if (id.Strategies != null)
                {
                    var staticStrat = id.Strategies.FirstOrDefault(s =>
                        string.Equals(s.Strategy, "STATIC_REPLACE", StringComparison.OrdinalIgnoreCase));
                    if (staticStrat != null && !string.IsNullOrEmpty(staticStrat.StaticReplacement))
                    {
                        replacement = staticStrat.StaticReplacement;
                    }
                }
                item.SubItems.Add(replacement);

                _list.Items.Add(item);
            }
            _list.EndUpdate();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _edit.Enabled = _list.SelectedItems.Count > 0;
            _remove.Enabled = _list.SelectedItems.Count > 0;
        }

        private void OnAdd(object? sender, EventArgs e)
        {
            var identifier = new Identifier();
            using var dlg = new CustomIdentifierForm(identifier);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _items.Add(identifier);
                RefreshList();
            }
        }

        private void OnEdit(object? sender, EventArgs e)
        {
            if (_list.SelectedIndices.Count == 0)
            {
                return;
            }
            int i = _list.SelectedIndices[0];
            using var dlg = new CustomIdentifierForm(_items[i]);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                RefreshList();
            }
        }

        private void OnRemove(object? sender, EventArgs e)
        {
            if (_list.SelectedIndices.Count == 0)
            {
                return;
            }
            if (MessageBox.Show("Remove the selected custom identifier?", "Custom Identifiers",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _items.RemoveAt(_list.SelectedIndices[0]);
                RefreshList();
            }
        }

        private static Identifier Clone(Identifier source) => new()
        {
            Classification = source.Classification,
            Pattern = source.Pattern,
            CaseSensitive = source.CaseSensitive,
            GroupNumber = source.GroupNumber,
            Enabled = source.Enabled,
            Strategies = source.Strategies?.Select(s => new IdentifierFilterStrategy
            {
                Strategy = s.Strategy,
                StaticReplacement = s.StaticReplacement,
                RedactionFormat = s.RedactionFormat,
                MaskCharacter = s.MaskCharacter,
                MaskLength = s.MaskLength,
                Condition = s.Condition,
                Salt = s.Salt,
                ReplacementScope = s.ReplacementScope
            }).ToList()
        };
    }

    /// <summary>Edits a single custom <see cref="Identifier"/>.</summary>
    internal sealed class CustomIdentifierForm : Form
    {
        private readonly Identifier _identifier;
        private readonly TextBox _classification = new();
        private readonly TextBox _pattern = new();
        private readonly TextBox _replaceWith = new();
        private readonly CheckBox _caseSensitive = new() { Text = "Case sensitive", AutoSize = true };
        private readonly Button _ok = new() { Text = "OK", DialogResult = DialogResult.OK };
        private readonly Button _cancel = new() { Text = "Cancel", DialogResult = DialogResult.Cancel };

        public CustomIdentifierForm(Identifier identifier)
        {
            _identifier = identifier;

            Text = "Custom Identifier";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(540, 350);
            AcceptButton = _ok;
            CancelButton = _cancel;

            var classLabel = new Label { Text = "Classification:", AutoSize = true, Location = new Point(12, 18) };
            _classification.SetBounds(190, 15, 335, 23);

            var patternLabel = new Label { Text = "Pattern to match (regex):", AutoSize = true, Location = new Point(12, 50) };
            _pattern.SetBounds(190, 47, 335, 23);

            var patternHelp = new Label
            {
                Text = "Enter a word or phrase, or use regular-expression syntax for advanced matching.",
                AutoSize = false,
                Location = new Point(190, 74),
                Size = new Size(335, 38),
                ForeColor = SystemColors.GrayText
            };

            var replaceLabel = new Label { Text = "Replace with:", AutoSize = true, Location = new Point(12, 124) };
            _replaceWith.SetBounds(190, 121, 335, 23);

            _caseSensitive.Location = new Point(190, 155);

            var examples = new GroupBox
            {
                Text = "Examples",
                Location = new Point(12, 190),
                Size = new Size(513, 92)
            };

            var examplesText = new Label
            {
                AutoSize = false,
                Location = new Point(12, 22),
                Size = new Size(485, 62),
                Text =
                    "Plain text: Acme Corporation" + Environment.NewLine +
                    @"Regex: \b[A-Z0-9_-]{6,}\b  (matches 6 or more uppercase letters, digits, underscores, or hyphens)"
            };
            examples.Controls.Add(examplesText);

            _ok.SetBounds(335, 300, 90, 34);
            _cancel.SetBounds(431, 300, 94, 34);

            Controls.AddRange(new Control[]
            {
                classLabel, _classification,
                patternLabel, _pattern, patternHelp,
                replaceLabel, _replaceWith,
                _caseSensitive, examples, _ok, _cancel
            });

            _classification.Text = identifier.Classification ?? string.Empty;
            _pattern.Text = identifier.Pattern ?? string.Empty;
            _caseSensitive.Checked = identifier.CaseSensitive;

            if (identifier.Strategies != null)
            {
                var existingStatic = identifier.Strategies.FirstOrDefault(s =>
                    string.Equals(s.Strategy, "STATIC_REPLACE", StringComparison.OrdinalIgnoreCase));
                if (existingStatic != null)
                {
                    _replaceWith.Text = existingStatic.StaticReplacement ?? string.Empty;
                }
            }

            _ok.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(_pattern.Text))
                {
                    MessageBox.Show(this,
                        "Enter a word, phrase, or regular expression to match.",
                        "Custom Identifier", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                    _pattern.Focus();
                    return;
                }

                if (!RegexSafety.IsValidPattern(_pattern.Text, out string? error))
                {
                    MessageBox.Show(this,
                        "That pattern isn't a valid regular expression:" + Environment.NewLine + Environment.NewLine + error,
                        "Custom Identifier", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                    _pattern.Focus();
                    return;
                }

                _identifier.Classification = _classification.Text;
                _identifier.Pattern = _pattern.Text;
                _identifier.CaseSensitive = _caseSensitive.Checked;

                if (!string.IsNullOrEmpty(_replaceWith.Text))
                {
                    var strategy = new IdentifierFilterStrategy();
                    strategy.Strategy = "STATIC_REPLACE";
                    strategy.StaticReplacement = _replaceWith.Text;
                    strategy.ReplacementScope = "DOCUMENT";
                    _identifier.Strategies = [strategy];
                }
                else
                {
                    _identifier.Strategies = null;
                }
            };

            ModernTheme.Apply(this);
            ModernTheme.MakePrimary(_ok);
        }
    }
}
