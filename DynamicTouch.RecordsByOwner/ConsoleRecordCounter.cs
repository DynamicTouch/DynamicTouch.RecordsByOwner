using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;

namespace DynamicTouch.RecordsByOwner;

public sealed class ConsoleRecordCounter
{
    private readonly IOrganizationService _service;
    public ConsoleRecordCounter(IOrganizationService service) => _service = service ?? throw new ArgumentNullException(nameof(service));

    public Task RunAsync()
    {
        Console.WriteLine("Loading shared user, solution, and entity data...");
        var catalog = RecordsByOwnerCatalog.Load(_service);
        var solution = SelectSolution(catalog.Solutions);
        var users = SelectUsers(catalog.Users);
        var entities = SelectEntities(catalog.GetEntitiesForSolution(solution.Id));
        if (users.Count == 0 || entities.Count == 0)
        {
            Console.WriteLine("No users or entities were selected.");
            return Task.CompletedTask;
        }

        var results = new RecordsByOwnerWorker(_service).Count(entities, users, (done, total) => Console.Write($"\rCounting records: {done}/{total}"));
        Console.WriteLine();
        Console.WriteLine($"Solution: {solution.Name}\n");
        foreach (var group in results.GroupBy(result => result.Entity.DisplayName?.UserLocalizedLabel?.Label ?? result.Entity.LogicalName))
        {
            Console.WriteLine(group.Key);
            foreach (var result in group)
            {
                var identity = string.IsNullOrWhiteSpace(result.User.Email) ? result.User.Name : $"{result.User.Name} <{result.User.Email}>";
                Console.WriteLine($"  {identity}: {result.Error ?? result.Count.ToString()}");
            }
        }
        return Task.CompletedTask;
    }

    private static Solution SelectSolution(IReadOnlyList<Solution> values)
    {
        if (values.Count == 0) throw new InvalidOperationException("No solutions were returned.");
        for (var i = 0; i < values.Count; i++) Console.WriteLine($"{i + 1}. {values[i].Name}{(values[i].IsActive ? " (Active Solution)" : "")}");
        var active = values.ToList().FindIndex(solution => solution.IsActive);
        while (true)
        {
            Console.Write(active >= 0 ? $"Select a solution (Enter for {values[active].Name}): " : $"Select a solution (1-{values.Count}): ");
            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input) && active >= 0) return values[active];
            if (int.TryParse(input, out var index) && index >= 1 && index <= values.Count) return values[index - 1];
            Console.WriteLine("Enter a listed number.");
        }
    }

    private static List<User> SelectUsers(IReadOnlyList<User> users)
    {
        while (true)
        {
            Console.Write("Search users by name or email (Enter for all): ");
            var search = Console.ReadLine()?.Trim() ?? "";
            var filtered = string.IsNullOrEmpty(search) ? users.ToList() : users.Where(user =>
                (user.Name ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (user.Email ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (filtered.Count == 0) { Console.WriteLine("No users matched that search."); continue; }
            var selected = SelectNumbers(filtered, user => string.IsNullOrWhiteSpace(user.Email) ? user.Name : $"{user.Name} <{user.Email}>", "users");
            if (selected.Count > 0) return selected;
        }
    }

    private static List<EntityMetadata> SelectEntities(IReadOnlyList<EntityMetadata> entities) =>
        SelectNumbers(entities, entity => $"{entity.DisplayName?.UserLocalizedLabel?.Label ?? entity.LogicalName} [{entity.LogicalName}]", "entities");

    private static List<T> SelectNumbers<T>(IReadOnlyList<T> values, Func<T, string> display, string label)
    {
        if (values.Count == 0) { Console.WriteLine($"No {label} match the selected solution/search."); return new List<T>(); }
        for (var i = 0; i < values.Count; i++) Console.WriteLine($"{i + 1}. {display(values[i])}");
        while (true)
        {
            Console.Write($"Enter comma-separated {label} numbers, or * for all: ");
            var input = Console.ReadLine()?.Trim();
            if (input == "*") return values.ToList();
            if (string.IsNullOrWhiteSpace(input)) return new List<T>();
            var result = new List<T>();
            var valid = true;
            foreach (var part in input.Split(','))
            {
                if (!int.TryParse(part.Trim(), out var index) || index < 1 || index > values.Count) { valid = false; break; }
                if (!result.Contains(values[index - 1])) result.Add(values[index - 1]);
            }
            if (valid && result.Count > 0) return result;
            Console.WriteLine("Use listed numbers separated by commas, or *.");
        }
    }
}
