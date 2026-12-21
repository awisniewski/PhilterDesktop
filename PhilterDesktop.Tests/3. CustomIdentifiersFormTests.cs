/*
 * Copyright 2026 Philterd, LLC
 *
 * Added 2026: Unit tests for CustomIdentifiersForm and CustomIdentifierForm
 * "Replace with" (STATIC_REPLACE) UI functionality.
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

using System.Reflection;
using System.Runtime.ExceptionServices;
using Phileas.Policy.Filters;
using Phileas.Policy.Filters.Strategies;
using PhilterDesktop.PolicyEditing;
using Xunit;

namespace PhilterDesktop.Tests
{
    public sealed class CustomIdentifiersFormTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void RunOnStaThread(Action action)
        {
            Exception? captured = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    captured = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (captured != null)
            {
                ExceptionDispatchInfo.Capture(captured).Throw();
            }
        }

        [Fact]
        public void CustomIdentifierForm_SetsStaticReplaceStrategy_WhenReplaceWithProvided()
        {
            RunOnStaThread(() =>
            {
                var identifier = new Identifier();
                using var form = new CustomIdentifierForm(identifier);

                var classBox = (TextBox)typeof(CustomIdentifierForm).GetField("_classification", Flags)!.GetValue(form)!;
                var patternBox = (TextBox)typeof(CustomIdentifierForm).GetField("_pattern", Flags)!.GetValue(form)!;
                var replaceBox = (TextBox)typeof(CustomIdentifierForm).GetField("_replaceWith", Flags)!.GetValue(form)!;
                var caseCheck = (CheckBox)typeof(CustomIdentifierForm).GetField("_caseSensitive", Flags)!.GetValue(form)!;
                var okButton = (Button)typeof(CustomIdentifierForm).GetField("_ok", Flags)!.GetValue(form)!;

                classBox.Text = "CandyPlace";
                patternBox.Text = "wonka";
                replaceBox.Text = "Charlie";
                caseCheck.Checked = true;

                okButton.PerformClick();

                Assert.Equal("CandyPlace", identifier.Classification);
                Assert.Equal("wonka", identifier.Pattern);
                Assert.True(identifier.CaseSensitive);
                Assert.NotNull(identifier.Strategies);
                Assert.Single(identifier.Strategies);
                Assert.Equal("STATIC_REPLACE", identifier.Strategies[0].Strategy);
                Assert.Equal("Charlie", identifier.Strategies[0].StaticReplacement);
                Assert.Equal("DOCUMENT", identifier.Strategies[0].ReplacementScope);
            });
        }

        [Fact]
        public void CustomIdentifierForm_LoadsAndClearsStaticReplaceStrategy()
        {
            RunOnStaThread(() =>
            {
                var strategy = new IdentifierFilterStrategy
                {
                    Strategy = "STATIC_REPLACE",
                    StaticReplacement = "Charlie",
                    ReplacementScope = "DOCUMENT"
                };
                var identifier = new Identifier
                {
                    Classification = "CandyPlace",
                    Pattern = "wonka",
                    Strategies = [strategy]
                };

                using var form = new CustomIdentifierForm(identifier);
                var replaceBox = (TextBox)typeof(CustomIdentifierForm).GetField("_replaceWith", Flags)!.GetValue(form)!;
                var okButton = (Button)typeof(CustomIdentifierForm).GetField("_ok", Flags)!.GetValue(form)!;

                Assert.Equal("Charlie", replaceBox.Text);

                replaceBox.Text = string.Empty;
                okButton.PerformClick();

                Assert.Null(identifier.Strategies);
            });
        }

        [Fact]
        public void CustomIdentifiersForm_DisplaysReplaceWithColumnAndClonesStrategies()
        {
            RunOnStaThread(() =>
            {
                var strategy = new IdentifierFilterStrategy
                {
                    Strategy = "STATIC_REPLACE",
                    StaticReplacement = "Charlie",
                    ReplacementScope = "DOCUMENT"
                };
                var existing = new List<Identifier>
                {
                    new()
                    {
                        Classification = "CandyPlace",
                        Pattern = "wonka",
                        Strategies = [strategy]
                    }
                };

                using var form = new CustomIdentifiersForm(existing);
                var listView = (ListView)typeof(CustomIdentifiersForm).GetField("_list", Flags)!.GetValue(form)!;

                Assert.Equal(3, listView.Columns.Count);
                Assert.Single(listView.Items);
                Assert.Equal("CandyPlace", listView.Items[0].SubItems[0].Text);
                Assert.Equal("wonka", listView.Items[0].SubItems[1].Text);
                Assert.Equal("Charlie", listView.Items[0].SubItems[2].Text);

                Assert.Single(form.Identifiers);
                Assert.NotSame(existing[0].Strategies, form.Identifiers[0].Strategies);
                Assert.Equal("Charlie", form.Identifiers[0].Strategies![0].StaticReplacement);
            });
        }
    }
}
