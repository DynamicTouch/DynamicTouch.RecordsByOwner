using McTools.Xrm.Connection;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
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

        private sealed class PluginData
        {
            public List<User> Users { get; set; }
            public List<Solution> Solutions { get; set; }
            public List<SolutionComponent> SolutionComponents { get; set; }
            public List<EntityMetadata> Entities { get; set; }
        }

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
                    var data = new PluginData
                    {
                        Users = RetrieveAll(new QueryExpression("systemuser")
                        {
                            ColumnSet = new ColumnSet("fullname", "internalemailaddress"),
                            NoLock = true
                        }).Entities.Select(entity => new User
                        {
                            Id = entity.Id,
                            Name = entity.GetAttributeValue<string>("fullname") ?? "(no name)",
                            Email = entity.GetAttributeValue<string>("internalemailaddress")
                        }).OrderBy(user => user.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
                        Solutions = RetrieveAll(new QueryExpression("solution")
                        {
                            ColumnSet = new ColumnSet("friendlyname", "uniquename", "ismanaged"),
                            NoLock = true
                        }).Entities.Select(entity => new Solution
                        {
                            Id = entity.Id,
                            Name = entity.GetAttributeValue<string>("friendlyname") ?? entity.GetAttributeValue<string>("uniquename"),
                            UniqueName = entity.GetAttributeValue<string>("uniquename"),
                            IsActive = IsActiveSolution(
                                entity.GetAttributeValue<string>("friendlyname"),
                                entity.GetAttributeValue<string>("uniquename"))
                        }).OrderByDescending(solution => solution.IsActive)
                          .ThenBy(solution => solution.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
                        SolutionComponents = RetrieveAll(new QueryExpression("solutioncomponent")
                        {
                            ColumnSet = new ColumnSet("objectid", "solutionid"),
                            NoLock = true,
                            Distinct = true,
                            Criteria = { Conditions = { new ConditionExpression("componenttype", ConditionOperator.Equal, 1) } }
                        }).Entities.Select(entity => new SolutionComponent
                        {
                            EntityId = entity.GetAttributeValue<Guid>("objectid"),
                            SolutionId = entity.GetAttributeValue<EntityReference>("solutionid")?.Id ?? Guid.Empty
                        }).ToList()
                    };

                    var metadataRequest = new RetrieveAllEntitiesRequest
                    {
                        EntityFilters = EntityFilters.Entity
                    };
                    var metadataResponse = (RetrieveAllEntitiesResponse)Service.Execute(metadataRequest);
                    data.Entities = metadataResponse.EntityMetadata
                        .Where(entity => entity.OwnershipType == OwnershipTypes.UserOwned)
                        .ToList();
                    args.Result = data;
                },
                PostWorkCallBack = args =>
                {
                    if (args.Error != null)
                    {
                        MessageBox.Show(args.Error.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    var data = args.Result as PluginData;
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

        private EntityCollection RetrieveAll(QueryExpression query)
        {
            var results = new EntityCollection();
            query.PageInfo = new PagingInfo { PageNumber = 1, Count = 5000 };
            EntityCollection page;
            do
            {
                page = Service.RetrieveMultiple(query);
                results.Entities.AddRange(page.Entities);
                if (page.MoreRecords)
                {
                    query.PageInfo.PageNumber++;
                    query.PageInfo.PagingCookie = page.PagingCookie;
                }
            } while (page.MoreRecords);
            return results;
        }

        private static bool IsActiveSolution(string friendlyName, string uniqueName)
        {
            return string.Equals(uniqueName, "active", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(friendlyName, "active", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(friendlyName, "active solution", StringComparison.OrdinalIgnoreCase);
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
            WorkAsync(new WorkAsyncInfo
            {
                Message = "Queuing records",
                Work = (worker, args) =>
                {
                    var items = EntityItems.Where(en =>
                                            en.CountRecords == true
                                            && en.CountStatus != CountStatus.Ready
                                            && en.CountStatus != CountStatus.Error
                                            && en.Visible == true).ToList();
                    if (items.Count == 0)
                        return;

                    items.ForEach(en =>
                    {
                        en.QueueQueries(true);
                    }
                    );
                    
                    
                    ExecuteMultipleRequest req = new ExecuteMultipleRequest()
                    {
                        Settings = new ExecuteMultipleSettings()
                        {
                            ContinueOnError = true,
                            ReturnResponses = true
                        },
                        Requests = new OrganizationRequestCollection()
                    };
                    const int maxRequestsPerBatch = 1000;
                    foreach (var entity in items)
                    {
                        var remaining = maxRequestsPerBatch - req.Requests.Count;
                        if (remaining <= 0) break;
                        req.Requests.AddRange(entity.GetRequests(remaining));
                    }
                    args.Result = req;
                },
                PostWorkCallBack = (args) =>
                {
                    UpdateEntityGridView();


                    var result = args.Result as ExecuteMultipleRequest;

                    if (result != null && result.Requests.Count > 0)
                    {
                        ProcessCount(result);
                    }
                    else
                        UpdateEntityGridView();
                }
            }
            ); 


        }


        private void ProcessCount(ExecuteMultipleRequest requests)
        {
            foreach (var f in requests.Requests)
            {
                QueryExpression query = (QueryExpression)((RetrieveMultipleRequest)f).Query;
                var x = EntityItems.Where(e => e.LogicalName == query.EntityName).FirstOrDefault();
                x.SetCounting(query);
            }

            UpdateEntityGridView();

            WorkAsync(new WorkAsyncInfo
            {
                Message = "Counting records",
                Work = (worker, args) =>
                {
                    args.Result = Service.Execute(requests);
                },
                PostWorkCallBack = (args) =>
                {
                    if (args.Error != null)
                    {
                        MessageBox.Show(args.Error.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        foreach (var request in requests.Requests.OfType<RetrieveMultipleRequest>())
                        {
                            var query = request.Query as QueryExpression;
                            var ownerCondition = query?.Criteria.Conditions.FirstOrDefault(condition => condition.AttributeName == "ownerid");
                            if (query != null && ownerCondition?.Values.FirstOrDefault() is Guid userId)
                            {
                                EntityItems.FirstOrDefault(item => item.LogicalName == query.EntityName)?.SetError(userId);
                            }
                        }
                        UpdateEntityGridView();
                        return;
                    }
                    var result = args.Result as ExecuteMultipleResponse;
                    if (result != null)
                    {

                        List<RetrieveMultipleResponse> lstResop = result.Responses
                            .Where(response => response.Fault == null)
                            .Select(response => response.Response as RetrieveMultipleResponse)
                            .Where(response => response != null)
                            .ToList();
                        foreach (var entityItem in EntityItems)
                        {
                            var entityResponses = lstResop
                                .Where(response => response.EntityCollection.EntityName == entityItem.LogicalName)
                                .ToList();
                            if (entityResponses.Count > 0) entityItem.ProcessResponses(entityResponses);
                        }
                        
                        List<ExecuteMultipleResponseItem> lstError = result.Responses.Where(s => s.Fault != null).Select(r => r as ExecuteMultipleResponseItem).ToList();
                        lstError.ForEach(e =>
                        {
                            var reque = requests.Requests[e.RequestIndex] as RetrieveMultipleRequest;
                            QueryExpression qe = (QueryExpression)reque.Query;
                            Guid userId = (Guid)qe.Criteria.Conditions.ToList().First().Values[0];
                            EntityItems.Where(ent => ent.LogicalName == qe.EntityName).First().SetError(userId);
                        }
                        );
                        QueueRecords();
                    }
                }
            });
        }
    }
}
