using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Label = System.Windows.Forms.Label;

namespace DynamicTouch.RecordsByOwner
{
    internal sealed class RecordDetailsControl : UserControl
    {
        private readonly ComboBox ownerFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        private readonly Button previous = new Button { Text = "← Previous", AccessibleName = "Previous", AutoSize = true };
        private readonly Button next = new Button { Text = "Next →", AccessibleName = "Next", AutoSize = true };
        private readonly Button tableOverview = new Button
        {
            Text = "▦ Table overview", AccessibleName = "Table overview", AutoSize = true, Enabled = false
        };
        private readonly Label pageStatus = new Label { AutoSize = true, Margin = new Padding(6, 8, 0, 0) };
        private readonly Label impactNotice = new Label { Dock = DockStyle.Fill };
        private readonly TreeView impact = new TreeView { Dock = DockStyle.Fill, ShowNodeToolTips = true };
        private readonly DataGridView records = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private readonly SemaphoreSlim requestGate = new SemaphoreSlim(1);
        private readonly List<string> cookies = new List<string> { null };
        private CancellationTokenSource pageRequest;
        private CancellationTokenSource impactRequest;
        private RecordDetailsReader reader;
        private IOrganizationService service;
        private EntityMetadata table;
        private User[] owners = Array.Empty<User>();
        private string organizationUrl;
        private int currentPage = 1;
        private bool updatingOwners;

        public RecordDetailsControl()
        {
            Dock = DockStyle.Fill;
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill, Size = new Size(600, 220), SplitterDistance = 300,
                SplitterWidth = 8, Panel1MinSize = 140, Panel2MinSize = 140
            };
            var recordsHeader = new Panel
            {
                Dock = DockStyle.Top, Padding = new Padding(8, 6, 8, 6),
                BackColor = SystemColors.Info, ForeColor = SystemColors.InfoText
            };
            var impactHeader = new Panel
            {
                Dock = DockStyle.Top, Padding = recordsHeader.Padding,
                BackColor = SystemColors.Info, ForeColor = SystemColors.InfoText
            };
            var titleFont = new Font(Font, FontStyle.Bold);
            Disposed += (_, __) => titleFont.Dispose();
            var recordsTitle = new Label
            {
                Dock = DockStyle.Fill, Font = titleFont, Text = "Records", TextAlign = ContentAlignment.MiddleLeft
            };
            var recordsHeading = new Panel { Dock = DockStyle.Top, Height = Math.Max(titleFont.Height + 4, tableOverview.PreferredSize.Height) };
            tableOverview.Dock = DockStyle.Right;
            tableOverview.ForeColor = SystemColors.ControlText;
            tableOverview.AccessibleDescription = "Clear the selected record and show all cascading relationships for this table.";
            recordsHeading.Controls.Add(recordsTitle);
            recordsHeading.Controls.Add(tableOverview);
            var recordsNotice = new Label
            {
                Dock = DockStyle.Fill, Padding = new Padding(0, 3, 0, 0),
                Text = "Select a record to see the impact of changing its owner."
            };
            var impactTitle = new Label
            {
                Dock = DockStyle.Top, Font = titleFont, Text = "Owner change preview",
                Height = recordsHeading.Height, TextAlign = ContentAlignment.MiddleLeft
            };
            var filters = new FlowLayoutPanel { Dock = DockStyle.Bottom, WrapContents = false, Height = ownerFilter.PreferredHeight + 6 };
            filters.Controls.Add(new Label { Text = "Owner", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            filters.Controls.Add(ownerFilter);
            filters.Visible = false;
            recordsHeader.Controls.Add(recordsNotice);
            recordsHeader.Controls.Add(filters);
            recordsHeader.Controls.Add(recordsHeading);
            impactHeader.Controls.Add(impactNotice);
            impactHeader.Controls.Add(impactTitle);

            var navigation = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(5, 3, 5, 3) };
            navigation.Controls.AddRange(new Control[] { previous, next, pageStatus });
            records.BackgroundColor = SystemColors.Window;
            records.Columns.Add("recordName", "Record");
            records.Columns["recordName"].MinimumWidth = 80;
            split.Panel1.Controls.Add(records);
            split.Panel1.Controls.Add(navigation);
            split.Panel1.Controls.Add(recordsHeader);
            split.Panel2.Controls.Add(impact);
            split.Panel2.Controls.Add(impactHeader);
            Controls.Add(split);

            void AlignHeaders()
            {
                var textWidth = Math.Max(1, split.Panel2.ClientSize.Width - impactHeader.Padding.Horizontal);
                var noticeHeight = TextRenderer.MeasureText(impactNotice.Text, impactNotice.Font,
                    new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                var recordsTextWidth = Math.Max(1, split.Panel1.ClientSize.Width - recordsHeader.Padding.Horizontal);
                var recordsNoticeHeight = TextRenderer.MeasureText(recordsNotice.Text, recordsNotice.Font,
                    new Size(recordsTextWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height
                    + recordsNotice.Padding.Vertical;
                var filterHeight = owners.Length > 1 ? filters.Height : 0;
                var headerHeight = recordsHeading.Height + Math.Max(noticeHeight, recordsNoticeHeight + filterHeight) + 4
                    + recordsHeader.Padding.Vertical;
                recordsHeader.Height = impactHeader.Height = headerHeight;
                ownerFilter.Width = Math.Max(75, Math.Min(260, filters.ClientSize.Width - filters.Controls[0].PreferredSize.Width - 12));
            }

            impactNotice.TextChanged += (_, __) => AlignHeaders();
            filters.VisibleChanged += (_, __) => AlignHeaders();
            split.Panel2.SizeChanged += (_, __) => AlignHeaders();
            SetImpactNotice(false);

            ownerFilter.SelectedIndexChanged += (_, __) =>
            {
                if (!updatingOwners) ResetPaging();
            };
            previous.Click += (_, __) => LoadPage(currentPage - 1);
            next.Click += (_, __) => LoadPage(currentPage + 1);
            tableOverview.Click += (_, __) =>
            {
                records.CurrentCell = null;
                records.ClearSelection();
                LoadImpact(null);
            };
            records.CurrentCellChanged += (_, __) =>
            {
                if (records.CurrentRow?.Tag is Entity record)
                    LoadImpact(record);
            };
            records.CellDoubleClick += (_, args) =>
            {
                if (args.RowIndex >= 0 && records.Rows[args.RowIndex].Tag is Entity record) OpenRecord(record);
            };
        }

        public void ShowTable(IOrganizationService connection, string url, EntityMetadata selectedTable, User[] selectedOwners)
        {
            if (service != connection)
            {
                service = connection;
                reader = new RecordDetailsReader(connection);
            }
            if (table == selectedTable && owners.Select(owner => owner.Id).SequenceEqual(selectedOwners.Select(owner => owner.Id)))
                return;

            var previousOwner = table == selectedTable && ownerFilter.SelectedIndex > 0
                ? owners[ownerFilter.SelectedIndex - 1].Id : Guid.Empty;
            table = selectedTable;
            organizationUrl = url;
            owners = selectedOwners;
            updatingOwners = true;
            try
            {
                ownerFilter.Items.Clear();
                ownerFilter.Items.Add("All selected owners");
                ownerFilter.Items.AddRange(owners.Select(owner => (object)owner.ToString()).ToArray());
                ownerFilter.SelectedIndex = Array.FindIndex(owners, owner => owner.Id == previousOwner) + 1;
                ownerFilter.Parent.Visible = owners.Length > 1;
            }
            finally { updatingOwners = false; }
            ResetPaging();
        }

        public void ResetDetails()
        {
            pageRequest?.Cancel();
            impactRequest?.Cancel();
            table = null;
            service = null;
            reader = null;
            tableOverview.Enabled = false;
            records.Rows.Clear();
            impact.Nodes.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pageRequest?.Cancel();
                impactRequest?.Cancel();
            }
            base.Dispose(disposing);
        }

        private void ResetPaging()
        {
            cookies.Clear();
            cookies.Add(null);
            LoadPage(1);
        }

        private async void LoadPage(int page)
        {
            if (table == null || page < 1 || page > cookies.Count) return;
            pageRequest?.Cancel();
            var request = new CancellationTokenSource();
            pageRequest = request;
            var selectedTable = table;
            var selectedReader = reader;
            var ownerIds = ownerFilter.SelectedIndex > 0
                ? new[] { owners[ownerFilter.SelectedIndex - 1].Id }
                : owners.Select(owner => owner.Id).ToArray();
            var cookie = cookies[page - 1];
            records.Rows.Clear();
            previous.Enabled = next.Enabled = false;
            pageStatus.Text = ownerIds.Length == 0 ? "Select an owner" : "Loading records…";
            try
            {
                impactRequest?.Cancel();
                if (ownerIds.Length == 0)
                {
                    LoadImpact(null);
                    return;
                }
                var pageRead = ReadAsync(() => selectedReader.ReadPage(selectedTable, ownerIds, page, cookie), request.Token);
                LoadImpact(null);
                var result = await pageRead;
                if (request.IsCancellationRequested || IsDisposed) return;

                currentPage = page;
                foreach (var record in result.Entities)
                {
                    var index = records.Rows.Add(RecordDetailsReader.RecordName(selectedTable, record));
                    records.Rows[index].Tag = record;
                }
                records.CurrentCell = null;
                records.ClearSelection();

                if (cookies.Count > page) cookies.RemoveRange(page, cookies.Count - page);
                if (result.MoreRecords) cookies.Add(result.PagingCookie);
                previous.Enabled = page > 1;
                next.Enabled = result.MoreRecords;
                pageStatus.Text = result.Entities.Count == 0 ? "No records found" : $"Page {page} · {result.Entities.Count} records";
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested && !IsDisposed)
                {
                    currentPage = page;
                    pageStatus.Text = "Couldn't load records";
                    MessageBox.Show(this, exception.Message, "Records", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    previous.Enabled = page > 1;
                }
            }
            finally
            {
                if (pageRequest == request) pageRequest = null;
                request.Dispose();
            }
        }

        private async void LoadImpact(Entity record)
        {
            tableOverview.Enabled = record != null;
            SetImpactNotice(record != null);
            impactRequest?.Cancel();
            var request = new CancellationTokenSource();
            impactRequest = request;
            var selectedTable = table;
            var selectedReader = reader;
            impact.Nodes.Clear();
            impact.Nodes.Add(record == null ? "Loading relationships…" : "Checking related records…");
            try
            {
                var result = await ReadAsync(() => selectedReader.ReadImpact(selectedTable, record, request.Token), request.Token);
                if (request.IsCancellationRequested || IsDisposed) return;
                impact.BeginUpdate();
                try
                {
                    impact.Nodes.Clear();
                    if (record == null)
                        AddImpactNode(impact.Nodes, result).Expand();
                    else
                    {
                        SetImpactNotice(true, result.IsPartial, result.IsTruncated);
                        var mainRecord = AddImpactNode(impact.Nodes, result);
                        if (result.Children.Count == 0)
                            mainRecord.Nodes.Add(result.IsPartial
                                ? "No relevant records found in completed checks"
                                : "No relevant records found");
                        mainRecord.Expand();
                    }
                }
                finally { impact.EndUpdate(); }
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested && !IsDisposed)
                {
                    impact.Nodes.Clear();
                    impact.Nodes.Add($"Couldn't check Assign impact · {exception.Message}");
                }
            }
            finally
            {
                if (impactRequest == request) impactRequest = null;
                request.Dispose();
            }
        }

        private void SetImpactNotice(bool hasRecord, bool isPartial = false, bool isTruncated = false)
        {
            var detail = hasRecord
                ? (isPartial ? "Some related records could not be checked." : "Shows matching related records visible to your connection.")
                : "Shows cascading Assign relationships for this table.";
            if (isTruncated)
            {
                detail = $"Showing the first {RecordDetailsReader.ImpactRecordLimit} related records. More matches were found.";
                if (isPartial) detail += " Some related records could not be checked.";
            }
            impactNotice.Text = $"Preview only. This tool makes no ownership changes.{Environment.NewLine}{detail}";
        }

        private async Task<T> ReadAsync<T>(Func<T> read, CancellationToken token)
        {
            await requestGate.WaitAsync(token);
            try { return await Task.Run(read, token); }
            finally { requestGate.Release(); }
        }

        private static TreeNode AddImpactNode(TreeNodeCollection parent, ImpactNode item)
        {
            var node = parent.Add(item.Text);
            node.ToolTipText = item.Relationship ?? item.Text;
            foreach (var child in item.Children) AddImpactNode(node.Nodes, child);
            return node;
        }

        private void OpenRecord(Entity record)
        {
            if (!Uri.TryCreate(organizationUrl, UriKind.Absolute, out var organization) ||
                (organization.Scheme != Uri.UriSchemeHttps && organization.Scheme != Uri.UriSchemeHttp))
            {
                MessageBox.Show(this, "The connection has no Dynamics web address.", "Open record");
                return;
            }
            var url = $"{organization.AbsoluteUri.TrimEnd('/')}/main.aspx?pagetype=entityrecord" +
                $"&etn={Uri.EscapeDataString(record.LogicalName)}&id={record.Id:D}";
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception exception)
            {
                MessageBox.Show(this, exception.Message, "Open record", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
