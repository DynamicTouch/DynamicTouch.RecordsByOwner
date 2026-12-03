using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace DynamicTouch.RecordsByOwner;

public sealed class RecordsByOwnerCatalog
{
    public List<User> Users { get; set; } = new();
    public List<Solution> Solutions { get; set; } = new();
    public List<SolutionComponent> SolutionComponents { get; set; } = new();
    public List<EntityMetadata> Entities { get; set; } = new();

    public static RecordsByOwnerCatalog Load(IOrganizationService service)
    {
        if (service == null) throw new ArgumentNullException(nameof(service));
        var users = RetrieveAll(service, new QueryExpression("systemuser")
        {
            ColumnSet = new ColumnSet("fullname", "internalemailaddress"),
            NoLock = true
        }).Entities.Select(entity => new User
        {
            Id = entity.Id,
            Name = entity.GetAttributeValue<string>("fullname") ?? "(no name)",
            Email = entity.GetAttributeValue<string>("internalemailaddress")
        }).OrderBy(user => user.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        var solutions = RetrieveAll(service, new QueryExpression("solution")
        {
            ColumnSet = new ColumnSet("friendlyname", "uniquename"),
            NoLock = true
        }).Entities.Select(entity => new Solution
        {
            Id = entity.Id,
            Name = entity.GetAttributeValue<string>("friendlyname") ?? entity.GetAttributeValue<string>("uniquename") ?? "(unnamed)",
            UniqueName = entity.GetAttributeValue<string>("uniquename"),
            IsActive = IsActiveSolution(entity.GetAttributeValue<string>("friendlyname"), entity.GetAttributeValue<string>("uniquename"))
        }).OrderByDescending(solution => solution.IsActive)
          .ThenBy(solution => solution.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        var components = RetrieveAll(service, new QueryExpression("solutioncomponent")
        {
            ColumnSet = new ColumnSet("objectid", "solutionid"),
            Distinct = true,
            NoLock = true,
            Criteria = { Conditions = { new ConditionExpression("componenttype", ConditionOperator.Equal, 1) } }
        }).Entities.Select(entity => new SolutionComponent
        {
            EntityId = entity.GetAttributeValue<Guid>("objectid"),
            SolutionId = entity.GetAttributeValue<EntityReference>("solutionid")?.Id ?? Guid.Empty
        }).ToList();

        var metadata = ((RetrieveAllEntitiesResponse)service.Execute(new RetrieveAllEntitiesRequest
        {
            EntityFilters = EntityFilters.Entity
        })).EntityMetadata.Where(entity => entity.OwnershipType == OwnershipTypes.UserOwned && !string.IsNullOrWhiteSpace(entity.LogicalName))
          .OrderBy(entity => entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName, StringComparer.CurrentCultureIgnoreCase)
          .ToList();

        return new RecordsByOwnerCatalog { Users = users, Solutions = solutions, SolutionComponents = components, Entities = metadata };
    }

    public List<EntityMetadata> GetEntitiesForSolution(Guid solutionId)
    {
        var entityIds = SolutionComponents.Where(component => component.SolutionId == solutionId).Select(component => component.EntityId).ToHashSet();
        return Entities.Where(entity => entity.MetadataId.HasValue && entityIds.Contains(entity.MetadataId.Value))
            .Where(entity => entity.LogicalName != "interactionforemail").ToList();
    }

    private static bool IsActiveSolution(string? name, string? uniqueName) =>
        string.Equals(uniqueName, "active", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, "active", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, "active solution", StringComparison.OrdinalIgnoreCase);

    private static EntityCollection RetrieveAll(IOrganizationService service, QueryExpression query)
    {
        var results = new EntityCollection();
        query.PageInfo = new PagingInfo { PageNumber = 1, Count = 5000 };
        EntityCollection page;
        do
        {
            page = service.RetrieveMultiple(query);
            results.Entities.AddRange(page.Entities);
            if (page.MoreRecords)
            {
                query.PageInfo.PageNumber++;
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
        } while (page.MoreRecords);
        return results;
    }
}
