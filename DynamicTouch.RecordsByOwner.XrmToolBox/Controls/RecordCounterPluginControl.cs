using McTools.Xrm.Connection;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using XrmToolBox.Extensibility;

namespace DynamicTouch.RecordsByOwner
{


    public partial class RecordCounterPluginControl : PluginControlBase
    {
        private Settings mySettings;
        private List<User> Users;
        private List<Solution> Solutions;
        private List<SolutionComponent> SolutionComponents;
        private List<EntityMetadata> Entities;
        private DataGridViewColumn sortColumn;
        private bool sortDescending = true;
        private readonly RecordDetailsControl recordDetails = new RecordDetailsControl();
        private readonly SplitContainer detailsSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            Size = new System.Drawing.Size(600, 450),
            SplitterDistance = 205,
            Panel2Collapsed = true
        };
        private EntityRecord detailEntity;
        private string organizationUrl;
        private readonly Panel countProgressStrip = new Panel
        {
            Dock = DockStyle.Top,
            Padding = new Padding(6, 4, 6, 4),
            Visible = false
        };
        private readonly ProgressBar countProgressBar = new ProgressBar
        {
            Dock = DockStyle.Left, Width = 320, MarqueeAnimationSpeed = 25, AccessibleName = "Count progress"
        };
        private readonly System.Windows.Forms.Label countProgressLabel = new System.Windows.Forms.Label
        {
            Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0),
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft, AutoEllipsis = true
        };

        public RecordCounterPluginControl()
        {
            InitializeComponent();
            splitContainer1.Panel2.Controls.Add(detailsSplit);
            detailsSplit.Panel1.Controls.Add(dataGridView1);
            countProgressStrip.Height = Font.Height + 14;
            countProgressStrip.Controls.Add(countProgressLabel);
            countProgressStrip.Controls.Add(countProgressBar);
            countProgressStrip.SizeChanged += (_, __) =>
                countProgressBar.Width = Math.Min(320, Math.Max(0, countProgressStrip.ClientSize.Width * 45 / 100));
            detailsSplit.Panel1.Controls.Add(countProgressStrip);
            detailsSplit.Panel2.Controls.Add(recordDetails);
            dataGridView1.CellClick += (_, args) =>
            {
                if (args.RowIndex < 0 || !(dataGridView1.Rows[args.RowIndex].DataBoundItem is EntityRecord entity)) return;
                detailEntity = entity;
                RefreshRecordDetails();
            };

            Entities = new List<EntityMetadata>();
            EntityItems = new BindingList<EntityRecord>();
            SolutionComponents = new List<SolutionComponent>();

            selectUsersAndSolutions1.checkedListBoxSolutions.ItemCheck += CheckedListBoxSolutions_ItemCheck;
            selectUsersAndSolutions1.checkedListBoxUsers.ItemCheck += CheckedListBoxUsers_ItemCheck;
            selectUsersAndSolutions1.UserSearchChanged += (sender, args) => ApplyUserFilter();
            selectUsersAndSolutions1.SolutionSearchChanged += (sender, args) => ApplySolutionFilter();
            sortColumn = dataGridViewTextBoxColumn2;
            logicalNameDataGridViewTextBoxColumn.SortMode = DataGridViewColumnSortMode.Programmatic;
            dataGridViewTextBoxColumn2.SortMode = DataGridViewColumnSortMode.Programmatic;
            dataGridView1.ColumnHeaderMouseClick += SortGridByColumn;
            entityRecordBindingSource.DataSource = new BindingList<EntityRecord>();
            RefreshGridOrder();
            dataGridView1.DoubleBuffered(true);
        }
        private void CheckedListBoxUsers_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (selectUsersAndSolutions1.IsUpdatingList) return;
            var user = selectUsersAndSolutions1.checkedListBoxUsers.Items[e.Index] as User;
            if (user == null) return;
            user.IsSelected = e.NewValue != CheckState.Unchecked;
            UpdateOwnerRecords(user);
        }
        private void UpdateOwnerRecords(User user)
        {
            foreach (var entity in EntityItems)
            {
                entity.AddOwner(new RecordByOwner
                {
                    Count = 0,
                    EntityId = entity.MetadataId,
                    UserId = user.Id,
                    UserName = user.Name,
                    IsSelected = user.IsSelected,
                    Status = CountStatus.None
                }, user.IsSelected, true);
            }
            UpdateEntityGridView();
        }
        private void ApplyUserFilter()
        {
            if (Users == null) return;
            var search = selectUsersAndSolutions1.UserSearchText.Trim();
            var visibleUsers = string.IsNullOrEmpty(search)
                ? Users
                : Users.Where(user =>
                    (user.Name ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (user.Email ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            selectUsersAndSolutions1.SetVisibleUsers(visibleUsers);
        }
        private void ApplySolutionFilter()
        {
            if (Solutions == null) return;
            var search = selectUsersAndSolutions1.SolutionSearchText.Trim();
            var visibleSolutions = string.IsNullOrEmpty(search)
                ? Solutions
                : Solutions.Where(solution =>
                    solution.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            selectUsersAndSolutions1.SetSolutions(visibleSolutions);
        }
        private void CheckedListBoxSolutions_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (selectUsersAndSolutions1.IsUpdatingList) return;
            if (!(selectUsersAndSolutions1.checkedListBoxSolutions.Items[e.Index] is Solution solution)) return;
            solution.IsSelected = e.NewValue != CheckState.Unchecked;
            UpdateEntityGridView();
        }
        private void UpdateEntityGridView()
        {
            var x = (from e in EntityItems
                     join sc in SolutionComponents on e.MetadataId equals sc.EntityId
                     join s in Solutions on sc.SolutionId equals s.Id
                     where s.IsSelected == true
                     select e).ToList();

            x.ForEach(e =>
            {
                e.Visible = true;
            }
            );
            EntityItems.Except(x).ToList().ForEach(y =>
                {
                    y.Visible = false;
                }
            );

            RefreshGridOrder();
            RefreshRecordDetails();
        }

        private void RefreshRecordDetails()
        {
            if (detailEntity == null) return;
            if (!detailEntity.Visible || !EntityItems.Contains(detailEntity))
            {
                CloseRecordDetails();
                return;
            }

            var table = Entities.FirstOrDefault(entity => entity.LogicalName == detailEntity.LogicalName);
            if (table == null || Service == null) return;
            detailsSplit.Panel2Collapsed = false;
            recordDetails.ShowTable(Service, organizationUrl, table, Users.Where(user => user.IsSelected).ToArray());
        }

        private void CloseRecordDetails()
        {
            detailEntity = null;
            detailsSplit.Panel2Collapsed = true;
            recordDetails.ResetDetails();
        }

        private void SortGridByColumn(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.ColumnIndex < 0) return;
            var column = dataGridView1.Columns[e.ColumnIndex];
            if (column != logicalNameDataGridViewTextBoxColumn && column != dataGridViewTextBoxColumn2) return;

            sortDescending = column == sortColumn ? !sortDescending : column == dataGridViewTextBoxColumn2;
            sortColumn.HeaderCell.SortGlyphDirection = SortOrder.None;
            sortColumn = column;
            RefreshGridOrder();
        }

        private void RefreshGridOrder()
        {
            var visible = EntityItems.Where(entity => entity.Visible);
            var names = StringComparer.OrdinalIgnoreCase;
            var ordered = sortColumn == dataGridViewTextBoxColumn2
                ? (sortDescending ? visible.OrderByDescending(entity => entity.RecordCount)
                    : visible.OrderBy(entity => entity.RecordCount)).ThenBy(entity => entity.LogicalName, names)
                : (sortDescending ? visible.OrderByDescending(entity => entity.LogicalName, names)
                    : visible.OrderBy(entity => entity.LogicalName, names));
            var rows = ordered.ToList();
            sortColumn.HeaderCell.SortGlyphDirection = sortDescending ? SortOrder.Descending : SortOrder.Ascending;
            if (rows.SequenceEqual(entityRecordBindingSource.List.Cast<EntityRecord>())) return;

            dataGridView1.EndEdit();
            var current = entityRecordBindingSource.Current as EntityRecord;
            var firstRow = dataGridView1.FirstDisplayedScrollingRowIndex;
            entityRecordBindingSource.DataSource = new BindingList<EntityRecord>(rows);
            var currentIndex = rows.IndexOf(current);
            if (currentIndex >= 0) entityRecordBindingSource.Position = currentIndex;
            if (firstRow >= 0 && rows.Count > 0)
                dataGridView1.FirstDisplayedScrollingRowIndex = Math.Min(firstRow, rows.Count - 1);
        }

        private void GetData()
        {
            WorkAsync(new WorkAsyncInfo
            {
                Message = "Loading users, solutions and entity metadata",
                Work = (worker, args) =>
                {
                    args.Result = RecordsByOwnerCatalog.Load(Service);
                },
                PostWorkCallBack = args =>
                {
                    if (args.Error != null)
                    {
                        MessageBox.Show(args.Error.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    var data = args.Result as RecordsByOwnerCatalog;
                    if (data == null) return;
                    Users = data.Users;
                    Solutions = data.Solutions;
                    SolutionComponents = data.SolutionComponents;
                    Entities = data.Entities;

                    var activeSolution = Solutions.FirstOrDefault(solution => solution.IsActive);
                    if (activeSolution != null) activeSolution.IsSelected = true;
                    ApplySolutionFilter();
                    ApplyUserFilter();

                    EntityItems.Clear();
                    foreach (var metadata in Entities.Where(entity => entity.LogicalName != "interactionforemail"))
                    {
                        EntityItems.Add(new EntityRecord
                        {
                            CountRecords = true,
                            Displayname = metadata.DisplayName?.UserLocalizedLabel?.Label ?? metadata.LogicalName,
                            LogicalName = metadata.LogicalName,
                            MetadataId = metadata.MetadataId,
                            Visible = false
                        });
                    }
                    UpdateEntityGridView();
                }
            });
        }

        private void MyPluginControl_Load(object sender, EventArgs e)
        {
            if (!SettingsManager.Instance.TryLoad(GetType(), out mySettings))
            {
                mySettings = new Settings();
                LogWarning("Settings not found => a new settings file has been created!");
            }
            else
            {
                LogInfo("Settings found and loaded");
            }
        }

        private void tsbClose_Click(object sender, EventArgs e)
        {
            CloseTool();
        }

        /// <summary>
        /// This event occurs when the plugin is closed
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void MyPluginControl_OnCloseTool(object sender, EventArgs e)
        {
            // Before leaving, save the settings
            SettingsManager.Instance.Save(GetType(), mySettings);
        }

        /// <summary>
        /// This event occurs when the connection has been updated in XrmToolBox
        /// </summary>
        public override void UpdateConnection(IOrganizationService newService, ConnectionDetail detail, string actionName, object parameter)
        {
            base.UpdateConnection(newService, detail, actionName, parameter);
            countProgressStrip.Visible = false;
            CloseRecordDetails();
            organizationUrl = detail?.WebApplicationUrl;
            if (mySettings != null && detail != null)
            {
                mySettings.LastUsedOrganizationWebappUrl = detail.WebApplicationUrl;
                LogInfo("Connection has changed to: {0}", detail.WebApplicationUrl);
            }
            GetData();
        }
        private void toolStripButton2_Click(object sender, EventArgs e)
        {
            QueueRecords();
        }

        private void tsbExportExcel_Click(object sender, EventArgs e)
        {
            var visibleEntities = EntityItems
                .Where(entity => entity.Visible && entity.CountRecords)
                .ToList();
            if (visibleEntities.Count == 0)
            {
                MessageBox.Show("Select a solution and at least one entity before exporting.",
                    "Export to Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = "xlsx",
                FileName = "RecordsByOwner-" + DateTime.Now.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture) + ".xlsx",
                Filter = "Excel workbook (*.xlsx)|*.xlsx",
                OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    var selectedSolutions = Solutions.Where(solution => solution.IsSelected).ToList();
                    var summaryRows = new List<IList<object>>
                    {
                        new object[] { "Solution(s)", "Entity", "Logical name", "Grid total count", "Selected owner count", "Status" }
                    };
                    var ownerRows = new List<IList<object>>
                    {
                        new object[] { "Solution(s)", "Entity", "Logical name", "Owner", "Email", "Count", "Status" }
                    };

                    foreach (var entity in visibleEntities)
                    {
                        var solutionNames = SolutionComponents
                            .Where(component => entity.MetadataId.HasValue && component.EntityId == entity.MetadataId.Value)
                            .Join(selectedSolutions, component => component.SolutionId, solution => solution.Id,
                                (component, solution) => solution.Name)
                            .Distinct()
                            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                            .ToList();
                        var solutionsText = string.Join(", ", solutionNames);
                        var selectedOwners = entity.OwnerRecords.Records
                            .Where(owner => owner.IsSelected)
                            .OrderBy(owner => owner.UserName, StringComparer.CurrentCultureIgnoreCase)
                            .ToList();

                        summaryRows.Add(new object[]
                        {
                            solutionsText,
                            entity.Displayname ?? string.Empty,
                            entity.LogicalName ?? string.Empty,
                            entity.RecordCount,
                            selectedOwners.Sum(owner => owner.Count),
                            entity.Status
                        });

                        foreach (var owner in selectedOwners)
                        {
                            var user = Users.FirstOrDefault(candidate => candidate.Id == owner.UserId);
                            ownerRows.Add(new object[]
                            {
                                solutionsText,
                                entity.Displayname ?? string.Empty,
                                entity.LogicalName ?? string.Empty,
                                owner.UserName ?? string.Empty,
                                user?.Email ?? string.Empty,
                                owner.Count,
                                owner.Status.ToString()
                            });
                        }
                    }

                    ExcelExporter.Export(dialog.FileName, summaryRows, ownerRows);
                    MessageBox.Show("The Excel export was created successfully.",
                        "Export to Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception exception)
                {
                    MessageBox.Show("The Excel export could not be created." + Environment.NewLine + exception.Message,
                        "Export to Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        
        private void QueueRecords()
        {
            if (Users == null || Service == null || !toolStripButton2.Enabled) return;
            dataGridView1.EndEdit();
            var entities = EntityItems.Where(entity => entity.Visible && entity.CountRecords).ToList();
            var selectedUsers = Users.Where(user => user.IsSelected).ToList();
            if (entities.Count == 0 || selectedUsers.Count == 0)
            {
                MessageBox.Show("Select at least one entity and one owner before counting.", "Count records", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var entityByName = entities.ToDictionary(entity => entity.LogicalName);
            var metadata = Entities.Where(entity => entityByName.ContainsKey(entity.LogicalName)).ToList();
            if (metadata.Count == 0) return;
            var service = Service;
            var solutions = Solutions;
            toolStripButton2.Enabled = false;
            tsbExportExcel.Enabled = false;
            var total = metadata.Count * selectedUsers.Count;
            var completed = 0;
            var completedBatches = 0;
            var gridOrderDirty = false;
            var clock = Stopwatch.StartNew();
            var lastProgressSecond = 0L;
            var progressTimer = new Timer(components) { Interval = 250 };
            progressTimer.Tick += (_, __) =>
            {
                if (IsDisposed || Service != service || Solutions != solutions) return;
                var elapsedSecond = clock.ElapsedMilliseconds / 1000;
                if (elapsedSecond == lastProgressSecond) return;
                lastProgressSecond = elapsedSecond;
                UpdateGridProgress();
                if (gridOrderDirty && sortColumn == dataGridViewTextBoxColumn2) RefreshGridOrder();
                gridOrderDirty = false;
            };

            var runOwners = new Dictionary<EntityRecord, Dictionary<Guid, RecordByOwner>>();
            try
            {
                countProgressBar.Value = 0;
                countProgressBar.Style = ProgressBarStyle.Marquee;
                UpdateGridProgress();
                countProgressStrip.Visible = true;

                WorkAsync(new WorkAsyncInfo
                {
                    Message = "Counting records…",
                    Work = (worker, args) => new RecordsByOwnerWorker(service).Count(
                        metadata, selectedUsers, batchCompleted: batch => worker.ReportProgress(0, batch)),
                    ProgressChanged = args =>
                    {
                        if (IsDisposed || Service != service || Solutions != solutions) return;
                        if (!(args.UserState is IReadOnlyList<RecordCountResult> batch)) return;

                        var changed = new HashSet<EntityRecord>();
                        foreach (var result in batch)
                        {
                            var entity = entityByName[result.Entity.LogicalName];
                            if (!runOwners.TryGetValue(entity, out var owners))
                                runOwners[entity] = owners = new Dictionary<Guid, RecordByOwner>();
                            if (!owners.TryGetValue(result.User.Id, out var owner))
                            {
                                owner = entity.OwnerRecords.Records.FirstOrDefault(item => item.UserId == result.User.Id);
                                if (owner == null)
                                {
                                    owner = new RecordByOwner
                                    {
                                        UserId = result.User.Id, UserName = result.User.Name,
                                        EntityId = entity.MetadataId, IsSelected = true
                                    };
                                    entity.OwnerRecords.Records.Add(owner);
                                }
                                owners.Add(result.User.Id, owner);
                            }
                            owner.Count = result.Count;
                            owner.Status = result.Error != null ? CountStatus.Error
                                : result.IsComplete ? CountStatus.Ready : CountStatus.Counting;
                            if (result.IsComplete) completed++;
                            changed.Add(entity);
                        }
                        completedBatches++;
                        UpdateGridProgress();
                        foreach (var entity in changed) entity.RefreshCountState();
                        gridOrderDirty = true;
                    },
                    PostWorkCallBack = args => FinishCount(args.Error)
                });
                progressTimer.Start();
            }
            catch (Exception exception)
            {
                FinishCount(exception);
            }

            void FinishCount(Exception exception)
            {
                progressTimer.Dispose();
                clock.Stop();
                if (IsDisposed) return;
                toolStripButton2.Enabled = true;
                tsbExportExcel.Enabled = true;
                countProgressStrip.Visible = false;
                if (Service != service || Solutions != solutions) return;

                if (gridOrderDirty && sortColumn == dataGridViewTextBoxColumn2) RefreshGridOrder();
                if (exception == null) return;

                foreach (var entry in runOwners)
                {
                    foreach (var owner in entry.Value.Values.Where(owner => owner.Status == CountStatus.Counting))
                        owner.Status = CountStatus.Error;
                    entry.Key.RefreshCountState();
                }
                MessageBox.Show(exception.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            int ProgressPercent() => (int)(100L * completed / total);

            void UpdateGridProgress()
            {
                if (completed > 0 && countProgressBar.Style != ProgressBarStyle.Continuous)
                    countProgressBar.Style = ProgressBarStyle.Continuous;
                countProgressBar.Value = ProgressPercent();
                countProgressLabel.Text = completedBatches == 0
                    ? $"Waiting for first batch · {clock.Elapsed:hh\\:mm\\:ss}"
                    : $"{completed:N0} / {total:N0} counts · Batch {completedBatches:N0} · {clock.Elapsed:hh\\:mm\\:ss}";
                countProgressLabel.Update();
            }
        }

    }
}
