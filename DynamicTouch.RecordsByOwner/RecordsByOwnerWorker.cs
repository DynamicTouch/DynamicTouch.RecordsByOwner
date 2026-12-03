using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace DynamicTouch.RecordsByOwner;

public sealed class RecordCountResult
{
    public EntityMetadata Entity { get; set; } = null!;
    public User User { get; set; } = null!;
    public int Count { get; set; }
    public string? Error { get; set; }
    public bool IsComplete { get; set; }
}

public sealed class RecordsByOwnerWorker
{
    private readonly IOrganizationService _service;
    public RecordsByOwnerWorker(IOrganizationService service) => _service = service ?? throw new ArgumentNullException(nameof(service));

    public IReadOnlyList<RecordCountResult> Count(IEnumerable<EntityMetadata> entities, IEnumerable<User> users,
        Action<int, int>? progress = null, Action<IReadOnlyList<RecordCountResult>>? batchCompleted = null)
    {
        var entityList = entities.ToList();
        var userList = users.ToList();
        var total = entityList.Count * userList.Count;
        var states = entityList.SelectMany(entity => userList.Select(user => new CountState(entity, user))).ToList();
        var pending = states.ToList();
        var batchSize = batchCompleted == null ? 1000 : 5;
        while (pending.Count > 0)
        {
            var batchStates = pending.Take(batchSize).ToList();
            pending.RemoveRange(0, batchStates.Count);
            var request = new ExecuteMultipleRequest
            {
                Settings = new ExecuteMultipleSettings { ContinueOnError = true, ReturnResponses = true },
                Requests = new OrganizationRequestCollection()
            };

            foreach (var state in batchStates)
            {
                var query = new QueryExpression(state.Entity.LogicalName!)
                {
                    ColumnSet = new ColumnSet("ownerid"),
                    NoLock = true,
                    PageInfo = new PagingInfo { PageNumber = state.PageNumber, Count = 5000, PagingCookie = state.Cookie }
                };
                query.Criteria.AddCondition("ownerid", ConditionOperator.Equal, state.User.Id);
                request.Requests.Add(new RetrieveMultipleRequest { Query = query });
            }

            try
            {
                var response = (ExecuteMultipleResponse)_service.Execute(request);
                foreach (var item in response.Responses)
                {
                    var state = batchStates[item.RequestIndex];
                    if (item.Fault != null)
                    {
                        state.Error = item.Fault.Message;
                        state.Done = true;
                        continue;
                    }

                    var page = ((RetrieveMultipleResponse)item.Response).EntityCollection;
                    state.Count += page.Entities.Count;
                    state.Cookie = page.PagingCookie;
                    state.PageNumber++;
                    if (page.MoreRecords) pending.Add(state);
                    else state.Done = true;
                }
            }
            catch (Exception exception)
            {
                foreach (var state in batchStates)
                {
                    state.Error = exception.Message;
                    state.Done = true;
                }
            }

            progress?.Invoke(states.Count(state => state.Done), total);
            batchCompleted?.Invoke(batchStates.Select(ToResult).ToList());
            if (batchCompleted != null) batchSize = 20;
        }
        return states.Select(ToResult).ToList();
    }

    private static RecordCountResult ToResult(CountState state) => new RecordCountResult
    {
        Entity = state.Entity,
        User = state.User,
        Count = state.Count,
        Error = state.Error,
        IsComplete = state.Done
    };

    private sealed class CountState
    {
        public CountState(EntityMetadata entity, User user) { Entity = entity; User = user; }
        public EntityMetadata Entity { get; }
        public User User { get; }
        public int Count { get; set; }
        public int PageNumber { get; set; } = 1;
        public string? Cookie { get; set; }
        public string? Error { get; set; }
        public bool Done { get; set; }
    }
}
