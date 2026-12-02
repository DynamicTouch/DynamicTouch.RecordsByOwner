using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace DynamicTouch.RecordsByOwner.ConsoleApp;

public sealed class ConsoleRecordCounter
{
    private readonly IOrganizationService _service;

    public ConsoleRecordCounter(IOrganizationService service) =>
        _service = service ?? throw new ArgumentNullException(nameof(service));

    public async Task RunAsync()
    {
        Console.WriteLine("Loading users, solutions, and entity metadata...");
        var users = RetrieveAll(new QueryExpression("systemuser")
        {
            ColumnSet = new ColumnSet("fullname", "internalemailaddress"),
            NoLock = true
        }).Entities.Select(entity => new UserChoice(
            entity.Id,
            entity.GetAttributeValue<string>("fullname") ?? "(no name)",
            entity.GetAttributeValue<string>("internalemailaddress")))
          .OrderBy(user => user.Name, StringComparer.CurrentCultureIgnoreCase)
          .ToList();

        var solutions = RetrieveAll(new QueryExpression("solution")
        {
            ColumnSet = new ColumnSet("friendlyname", "uniquename"),
            NoLock = true
        }).Entities.Select(entity => new SolutionChoice(
            entity.Id,
            entity.GetAttributeValue<string>("friendlyname") ?? entity.GetAttributeValue<string>("uniquename") ?? "(unnamed)",
            entity.GetAttributeValue<string>("uniquename")))
          .OrderByDescending(solution => solution.IsActive)
          .ThenBy(solution => solution.Name, StringComparer.CurrentCultureIgnoreCase)
          .ToList();

        var components = RetrieveAll(new QueryExpression("solutioncomponent")
        {
            ColumnSet = new ColumnSet("objectid", "solutionid"),
            Distinct = true,
            NoLock = true,
            Criteria = { Conditions = { new ConditionExpression("componenttype", ConditionOperator.Equal, 1) } }
        }).Entities.Select(entity => new SolutionComponentChoice(
            entity.GetAttributeValue<Guid>("objectid"),
            entity.GetAttributeValue<EntityReference>("solutionid")?.Id ?? Guid.Empty))
          .ToList();

        var metadata = ((RetrieveAllEntitiesResponse)_service.Execute(new RetrieveAllEntitiesRequest
        {
            EntityFilters = EntityFilters.Entity
        })).EntityMetadata
          .Where(entity => entity.OwnershipType == OwnershipTypes.UserOwned && !string.IsNullOrWhiteSpace(entity.LogicalName))
          .ToList();

        var selectedSolution = SelectSolution(solutions);
        var entityIds = components.Where(component => component.SolutionId == selectedSolution.Id)
            .Select(component => component.EntityId).ToHashSet();
        var availableEntities = metadata.Where(entity => entity.MetadataId.HasValue && entityIds.Contains(entity.MetadataId.Value))
            .Where(entity => entity.LogicalName != "interactionforemail")
            .OrderBy(entity => entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var selectedUsers = SelectUsers(users);
        var selectedEntities = SelectEntities(availableEntities);
        if (selectedUsers.Count == 0 || selectedEntities.Count == 0)
        {
            Console.WriteLine("No users or entities were selected.");
            return;
        }

        var total = selectedUsers.Count * selectedEntities.Count;
        var completed = 0;
        var results = new List<CountResult>();
        foreach (var entity in selectedEntities)
        {
            foreach (var user in selectedUsers)
            {
                try
                {
                    var count = CountOwnedRecords(entity.LogicalName!, user.Id);
                    results.Add(new CountResult(entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName!, user, count, null));
                }
                catch (Exception exception)
                {
                    results.Add(new CountResult(entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName!, user, null, exception.Message));
                }
                completed++;
                Console.Write($"\rCounting records: {completed}/{total}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Solution: {selectedSolution.Name}");
        Console.WriteLine();
        foreach (var entityGroup in results.GroupBy(result => result.EntityName))
        {
            Console.WriteLine(entityGroup.Key);
            foreach (var result in entityGroup)
            {
                var identity = string.IsNullOrWhiteSpace(result.User.Email) ? result.User.Name : $"{result.User.Name} <{result.User.Email}>";
                Console.WriteLine($"  {identity}: {result.Error ?? result.Count?.ToString() ?? "-"}");
            }
        }
        await Task.CompletedTask;
    }

    private int CountOwnedRecords(string logicalName, Guid userId)
    {
        var query = new QueryExpression(logicalName)
        {
            ColumnSet = new ColumnSet("ownerid"),
            NoLock = true,
            PageInfo = new PagingInfo { PageNumber = 1, Count = 5000 }
        };
        query.Criteria.AddCondition("ownerid", ConditionOperator.Equal, userId);
        var count = 0;
        EntityCollection page;
        do
        {
            page = _service.RetrieveMultiple(query);
            count += page.Entities.Count;
            if (page.MoreRecords)
            {
                query.PageInfo.PageNumber++;
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
        } while (page.MoreRecords);
        return count;
    }

    private EntityCollection RetrieveAll(QueryExpression query)
    {
        var results = new EntityCollection();
        query.PageInfo = new PagingInfo { PageNumber = 1, Count = 5000 };
        EntityCollection page;
        do
        {
            page = _service.RetrieveMultiple(query);
            results.Entities.AddRange(page.Entities);
            if (page.MoreRecords)
            {
                query.PageInfo.PageNumber++;
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
        } while (page.MoreRecords);
        return results;
    }

    private static SolutionChoice SelectSolution(IReadOnlyList<SolutionChoice> solutions)
    {
        if (solutions.Count == 0) throw new InvalidOperationException("No solutions were returned.");
        Console.WriteLine("Solutions:");
        for (var index = 0; index < solutions.Count; index++)
        {
            var solution = solutions[index];
            Console.WriteLine($"{index + 1}. {solution.Name}{(solution.IsActive ? " (Active Solution)" : "")}");
        }

        var activeIndex = solutions.ToList().FindIndex(solution => solution.IsActive);
        while (true)
        {
            Console.Write(activeIndex >= 0
                ? $"Select a solution (Enter for {solutions[activeIndex].Name}): "
                : $"Select a solution (1-{solutions.Count}): ");
            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input) && activeIndex >= 0) return solutions[activeIndex];
            if (int.TryParse(input, out var index) && index >= 1 && index <= solutions.Count) return solutions[index - 1];
            Console.WriteLine("Enter a listed number.");
        }
    }

    private static List<UserChoice> SelectUsers(IReadOnlyList<UserChoice> users)
    {
        if (users.Count == 0) return new List<UserChoice>();
        while (true)
        {
            Console.Write("Search users by name or email (Enter for all): ");
            var search = Console.ReadLine()?.Trim() ?? "";
            var filtered = string.IsNullOrEmpty(search) ? users : users.Where(user =>
                user.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (user.Email?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            if (filtered.Count == 0)
            {
                Console.WriteLine("No users matched that search.");
                continue;
            }
            var selected = SelectNumbers(filtered, user => string.IsNullOrWhiteSpace(user.Email)
                ? user.Name
                : $"{user.Name} <{user.Email}>", "users");
            if (selected is { Count: > 0 }) return selected;
        }
    }

    private static List<EntityMetadata> SelectEntities(IReadOnlyList<EntityMetadata> entities)
    {
        var selected = SelectNumbers(entities, entity =>
            $"{entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName} [{entity.LogicalName}]", "entities");
        return selected ?? new List<EntityMetadata>();
    }

    private static List<T>? SelectNumbers<T>(IReadOnlyList<T> values, Func<T, string> display, string label)
    {
        if (values.Count == 0)
        {
            Console.WriteLine($"No {label} match the selected solution/search.");
            return new List<T>();
        }
        Console.WriteLine($"Available {label}:");
        for (var index = 0; index < values.Count; index++) Console.WriteLine($"{index + 1}. {display(values[index])}");
        while (true)
        {
            Console.Write($"Enter comma-separated {label} numbers, or * for all: ");
            var input = Console.ReadLine()?.Trim();
            if (input == "*") return values.ToList();
            if (string.IsNullOrWhiteSpace(input)) return new List<T>();
            var indexes = input!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var result = new List<T>();
            var valid = true;
            foreach (var part in indexes)
            {
                if (!int.TryParse(part, out var index) || index < 1 || index > values.Count)
                {
                    valid = false;
                    break;
                }
                if (!result.Contains(values[index - 1])) result.Add(values[index - 1]);
            }
            if (valid && result.Count > 0) return result;
            Console.WriteLine("Use listed numbers separated by commas, or *.");
        }
    }

    private sealed record UserChoice(Guid Id, string Name, string? Email);

    private sealed record SolutionChoice(Guid Id, string Name, string? UniqueName)
    {
        public bool IsActive => string.Equals(UniqueName, "active", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(Name, "active", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(Name, "active solution", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record SolutionComponentChoice(Guid EntityId, Guid SolutionId);
    private sealed record CountResult(string EntityName, UserChoice User, int? Count, string? Error);
}
