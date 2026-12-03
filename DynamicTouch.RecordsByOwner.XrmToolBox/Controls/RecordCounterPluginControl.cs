using McTools.Xrm.Connection;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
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

        public RecordCounterPluginControl()
        {
            InitializeComponent();

            Entities = new List<EntityMetadata>();
            EntityItems = new BindingList<EntityRecord>();
            SolutionComponents = new List<SolutionComponent>();

            selectUsersAndSolutions1.checkedListBoxSolutions.ItemCheck += CheckedListBoxSolutions_ItemCheck;
            selectUsersAndSolutions1.checkedListBoxUsers.ItemCheck += CheckedListBoxUsers_ItemCheck;
            selectUsersAndSolutions1.UserSearchChanged += (sender, args) => ApplyUserFilter();
            entityRecordBindingSource.DataSource = EntityItems;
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
        private void CheckedListBoxSolutions_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (Solutions == null || e.Index >= Solutions.Count) return;
            Solutions[e.Index].IsSelected = (e.NewValue != CheckState.Unchecked);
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

            BindingList<EntityRecord> filtered = new BindingList<EntityRecord>(EntityItems.Where(obj => obj.Visible).ToList());
            dataGridView1.DataSource = filtered;
            dataGridView1.Refresh();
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
                    selectUsersAndSolutions1.SetSolutions(Solutions);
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
            var entities = EntityItems.Where(entity => entity.Visible && entity.CountRecords).ToList();
            var selectedUsers = Users.Where(user => user.IsSelected).ToList();
            if (entities.Count == 0 || selectedUsers.Count == 0)
            {
                MessageBox.Show("Select at least one entity and one owner before counting.", "Count records", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            WorkAsync(new WorkAsyncInfo
            {
                Message = "Counting records",
                Work = (worker, args) => args.Result = new RecordsByOwnerWorker(Service).Count(
                    entities.Select(item => Entities.First(metadata => metadata.LogicalName == item.LogicalName)),
                    selectedUsers),
                PostWorkCallBack = args =>
                {
                    if (args.Error != null)
                    {
                        MessageBox.Show(args.Error.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    var results = args.Result as IReadOnlyList<RecordCountResult>;
                    if (results == null) return;
                    foreach (var result in results)
                    {
                        var entity = EntityItems.FirstOrDefault(item => item.LogicalName == result.Entity.LogicalName);
                        if (entity == null) continue;
                        var owner = entity.OwnerRecords.Records.FirstOrDefault(item => item.UserId == result.User.Id);
                        if (owner == null)
                        {
                            owner = new RecordByOwner { UserId = result.User.Id, UserName = result.User.Name, EntityId = entity.MetadataId, IsSelected = true };
                            entity.OwnerRecords.Records.Add(owner);
                        }
                        owner.Count = result.Count;
                        owner.Status = result.Error == null ? CountStatus.Ready : CountStatus.Error;
                    }
                    foreach (var entity in entities) entity.RefreshCountState();
                    UpdateEntityGridView();
                }
            });
        }

    }
}
