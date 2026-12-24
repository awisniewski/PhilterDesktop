/*
 * Copyright 2026 Philterd, LLC

 * Modified 12/21/2026: Added TXT import support for Custom Identifiers.
 *   - Imports replacement/pattern pairs from a blank-line-separated TXT file.
 *   - Automatically applies STATIC_REPLACE with {{{replacement}}}.
 *   - Skips duplicate patterns and leaves existing identifiers unchanged.
 *
 * Modified 12/21/2026: Added "Replace with" (STATIC_REPLACE) UI support for Custom Identifiers.
 *   - CustomIdentifiersForm: Added "Replace With" ListView column and deep-cloned Identifier.Strategies.
 *   - CustomIdentifierForm: Added _replaceWith TextBox to read/write IdentifierFilterStrategy (Strategy = "STATIC_REPLACE").
 *   - Custome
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

using System.IO;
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
            HideSelection = false,
            MultiSelect = false
        };
        private static readonly Size ButtonSize = new(90, 34);

        private readonly Button _add = new() { Text = "Add…", Size = ButtonSize };
        private readonly Button _edit = new() { Text = "Edit…", Size = ButtonSize, Enabled = false };
        private readonly Button _remove = new() { Text = "Remove", Size = ButtonSize, Enabled = false };
        private readonly Button _moveUp = new() { Text = "Move Up", Size = ButtonSize, Enabled = false };
        private readonly Button _moveDown = new() { Text = "Move Down", Size = ButtonSize, Enabled = false };
        // Keep this wide enough for the full label at 100% and high-DPI scaling.
        private readonly Button _importExport = new() { Text = "Import / Export Rules…", Size = new Size(160, 48) };
        // Keep wrapper values as data, not controls owned by a temporary dialog.
        private string _replacementPrefix = "{{{";
        private string _replacementSuffix = "}}}";
        private readonly Button _ok = new() { Text = "OK", DialogResult = DialogResult.OK, Size = ButtonSize };
        private readonly Button _cancel = new() { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = ButtonSize };

        public List<Identifier> Identifiers => _items;

        public CustomIdentifiersForm(IEnumerable<Identifier> existing)
        {
            _items = existing.Select(Clone).ToList();

            Text = "Custom Identifiers";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(680, 500);
            MinimumSize = new Size(560, 440);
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
            _moveUp.Click += (_, _) => MoveSelected(-1);
            _moveDown.Click += (_, _) => MoveSelected(1);
            _importExport.Click += OnImportExportRules;

            ModernTheme.Apply(this);
            ModernTheme.MakePrimary(_ok);
        }

        private void BuildLayout()
        {
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.TopDown,
                Width = 184,
                Padding = new Padding(8)
            };
            buttons.Controls.AddRange(new Control[] { _add, _edit, _remove, _moveUp, _moveDown, _importExport });
        
            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 58,
                Padding = new Padding(8)
            };
            bottom.Controls.AddRange(new Control[] { _cancel, _ok });
        
            var listPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
        
            _list.Dock = DockStyle.Fill;
        
            listPanel.Controls.Add(_list);
        
            Controls.Add(listPanel);
            Controls.Add(buttons);
            Controls.Add(bottom);
        }

        private void RefreshList()
        {
            int selected = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;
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
            if (selected >= 0 && selected < _list.Items.Count)
            {
                _list.Items[selected].Selected = true;
                _list.Items[selected].Focused = true;
            }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            int selected = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;
            _edit.Enabled = selected >= 0;
            _remove.Enabled = selected >= 0;
            _moveUp.Enabled = selected > 0;
            _moveDown.Enabled = selected >= 0 && selected < _items.Count - 1;
        }

        private void MoveSelected(int offset)
        {
            if (_list.SelectedIndices.Count == 0) return;
            int selected = _list.SelectedIndices[0];
            int target = selected + offset;
            if (target < 0 || target >= _items.Count) return;

            (_items[selected], _items[target]) = (_items[target], _items[selected]);
            RefreshList();
            _list.Items[target].Selected = true;
            _list.Items[target].Focused = true;
            _list.EnsureVisible(target);
        }

        private void OnImportExportRules(object? sender, EventArgs e)
        {
            using var dialog = new Form
            {
                Text = "Import / Export Rules",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(520, 320),
                MinimumSize = new Size(500, 300),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

            var info = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Custom Identifier File Format\r\nEach entry has two nonblank lines: a classification name followed by one pattern. Separate entries with a blank line."
            };
            var example = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                TabStop = false,
                Font = new Font("Consolas", 9),
                Text = "Example:" + Environment.NewLine + "MainPC_IP" + Environment.NewLine + "192.168.1.1" + Environment.NewLine + Environment.NewLine + "Printer" + Environment.NewLine + "192.168.1.50"
            };
            var import = new Button { Text = "Import TXT…", Size = new Size(112, 36) };
            var export = new Button { Text = "Export TXT…", Size = new Size(112, 36) };
            var close = new Button { Text = "Close", DialogResult = DialogResult.OK, Size = new Size(90, 34) };
            export.Click += (_, _) => OnExport(this, EventArgs.Empty);

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 132,
                FlowDirection = FlowDirection.TopDown,
                Padding = new Padding(8)
            };
            actions.Controls.AddRange(new Control[] { import, export });

            var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            content.Controls.Add(example);
            content.Controls.Add(actions);

            // These TextBoxes belong to this temporary dialog. Never reuse controls
            // from the parent form: disposing this dialog would dispose them too.
            var replacementPrefix = new TextBox { Text = _replacementPrefix, Width = 72 };
            var replacementSuffix = new TextBox { Text = _replacementSuffix, Width = 72 };
            import.Click += (_, _) => OnImport(this, EventArgs.Empty, replacementPrefix.Text, replacementSuffix.Text);

            var wrapperPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(10, 8, 8, 4)
            };
            wrapperPanel.Controls.Add(new Label { Text = "Import wrapper (new entries only):", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
            wrapperPanel.Controls.Add(new Label { Text = "Prefix", AutoSize = true, Margin = new Padding(0, 5, 4, 0) });
            wrapperPanel.Controls.Add(replacementPrefix);
            wrapperPanel.Controls.Add(new Label { Text = "Suffix", AutoSize = true, Margin = new Padding(12, 5, 4, 0) });
            wrapperPanel.Controls.Add(replacementSuffix);

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8)
            };
            bottom.Controls.Add(close);

            layout.Controls.Add(info, 0, 0);
            layout.Controls.Add(content, 0, 1);
            layout.Controls.Add(wrapperPanel, 0, 2);
            layout.Controls.Add(bottom, 0, 3);
            dialog.Controls.Add(layout);

            ModernTheme.Apply(dialog);
            dialog.AcceptButton = close;
            dialog.ShowDialog(this);

            // Preserve the user's wrapper settings for the next time this dialog opens.
            _replacementPrefix = replacementPrefix.Text;
            _replacementSuffix = replacementSuffix.Text;
        }

        private void OnAdd(object? sender, EventArgs e)
        {
            var identifier = new Identifier
            {
                // New entries start with an empty pattern; existing entries keep their saved pattern.
                Pattern = string.Empty
            };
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

        private void OnImport(object? sender, EventArgs e, string replacementPrefix, string replacementSuffix)
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Import Custom Identifiers",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            List<string> lines;
            try
            {
                lines = File.ReadAllLines(dialog.FileName)
                    .Select(line => line.Trim())
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not read the selected file:" + Environment.NewLine + Environment.NewLine + ex.Message,
                    "Import Custom Identifiers", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int added = 0;
            int duplicates = 0;
            int conflicts = 0;
            int invalid = 0;

            // The file format is pairs of nonblank lines: replacement name, then regex/pattern.
            for (int i = 0; i + 1 < lines.Count; i += 2)
            {
                string replacementName = lines[i];
                string pattern = lines[i + 1];
                string replacement = ApplyImportWrapper(
                    replacementName, replacementPrefix, replacementSuffix);

                if (!RegexSafety.IsValidPattern(pattern, out _))
                {
                    invalid++;
                    continue;
                }

                // Treat an existing pattern as a duplicate or conflict. Do not silently
                // create two enabled identifiers for the same pattern with different outputs.
                Identifier? existing = _items.FirstOrDefault(id =>
                    string.Equals(id.Pattern, pattern, StringComparison.Ordinal));

                if (existing != null)
                {
                    string? existingReplacement = existing.Strategies?.FirstOrDefault(strategy =>
                        string.Equals(strategy.Strategy, "STATIC_REPLACE", StringComparison.OrdinalIgnoreCase))?.StaticReplacement;

                    if (string.Equals(existingReplacement, replacement, StringComparison.Ordinal))
                    {
                        duplicates++;
                    }
                    else
                    {
                        conflicts++;
                    }
                    continue;
                }

                var identifier = new Identifier
                {
                    Classification = replacementName,
                    Pattern = pattern,
                    CaseSensitive = false,
                    Enabled = true,
                    Strategies =
                    [
                        new IdentifierFilterStrategy
                        {
                            Strategy = "STATIC_REPLACE",
                            StaticReplacement = replacement,
                            ReplacementScope = "DOCUMENT"
                        }
                    ]
                };

                _items.Add(identifier);
                added++;
            }

            bool incompletePair = lines.Count % 2 != 0;
            RefreshList();

            string summary = $"Added: {added}{Environment.NewLine}" +
                             $"Already present: {duplicates}{Environment.NewLine}" +
                             $"Conflicting pattern (skipped): {conflicts}{Environment.NewLine}" +
                             $"Invalid regex (skipped): {invalid}";

            if (incompletePair)
            {
                summary += Environment.NewLine + "Warning: The file ended with an unmatched line, which was ignored.";
            }

            MessageBox.Show(this, summary, "Import Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        
        private void OnExport(object? sender, EventArgs e)
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Export Custom Identifiers",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                DefaultExt = "txt",
                AddExtension = true,
                FileName = "CustomIdentifiers.txt",
                OverwritePrompt = true
            };
        
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
        
            try
            {
                var output = new List<string>();
        
                foreach (Identifier id in _items)
                {
                    output.Add(id.Classification ?? string.Empty);
                    output.Add(id.Pattern ?? string.Empty);
                    output.Add(string.Empty);
                }
        
                File.WriteAllLines(dialog.FileName, output);
        
                MessageBox.Show(this,
                    $"Exported {_items.Count} custom identifier(s).",
                    "Export Complete",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Could not export the selected file:" + Environment.NewLine +
                    Environment.NewLine + ex.Message,
                    "Export Custom Identifiers",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }


        
        
        private static string ApplyImportWrapper(string replacement, string prefix, string suffix)
        {
            string value = replacement.Trim();
            prefix ??= string.Empty;
            suffix ??= string.Empty;

            // Avoid wrapping a value that already has the selected wrapper.
            if ((prefix.Length > 0 || suffix.Length > 0) &&
                value.StartsWith(prefix, StringComparison.Ordinal) &&
                value.EndsWith(suffix, StringComparison.Ordinal))
            {
                return value;
            }

            return prefix + value + suffix;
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
            MinimumSize = new Size(540, 350);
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