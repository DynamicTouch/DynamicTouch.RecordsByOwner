using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DynamicTouch.RecordsByOwner
{
    internal sealed class RecordDetailsReader
    {
        public const int ImpactRecordLimit = 20;
        private readonly IOrganizationService service;
        private Dictionary<string, EntityMetadata> metadata;

        public RecordDetailsReader(IOrganizationService service)
        {
            this.service = service;
        }

        public EntityCollection ReadPage(EntityMetadata table, Guid[] owners, int page, string cookie)
        {
            var columns = new ColumnSet(table.PrimaryIdAttribute, "ownerid");
            if (!string.IsNullOrEmpty(table.PrimaryNameAttribute))
                columns.AddColumn(table.PrimaryNameAttribute);

            var query = new QueryExpression(table.LogicalName)
            {
                ColumnSet = columns,
                PageInfo = new PagingInfo { Count = 20, PageNumber = page, PagingCookie = cookie }
            };
            query.Criteria.AddCondition("ownerid", ConditionOperator.In, owners.Cast<object>().ToArray());
            query.AddOrder(table.PrimaryIdAttribute, OrderType.Ascending);
            return service.RetrieveMultiple(query);
        }

        public ImpactNode ReadImpact(EntityMetadata table, Entity record, CancellationToken token)
        {
            if (metadata == null)
            {
                metadata = ((RetrieveAllEntitiesResponse)service.Execute(new RetrieveAllEntitiesRequest
                {
                    EntityFilters = EntityFilters.Entity | EntityFilters.Relationships
                })).EntityMetadata.Where(item => !string.IsNullOrEmpty(item.LogicalName))
                    .ToDictionary(item => item.LogicalName, StringComparer.OrdinalIgnoreCase);
            }

            var root = new ImpactNode(record == null ? TableName(table) : $"{TableName(table)} · {RecordName(table, record)}");
            var pending = new Queue<(ImpactNode Node, string Table, IReadOnlyList<Entity> Records)>();
            pending.Enqueue((root, table.LogicalName, record == null ? null : new[] { record }));
            var schemaTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { table.LogicalName };
            var recordNodes = new Dictionary<(string Table, Guid Id), ImpactNode>();
            var unreadable = new ImpactNode("Unavailable checks");
            if (record != null) recordNodes.Add((table.LogicalName, record.Id), root);

            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var (parent, parentTable, records) = pending.Dequeue();
                if (!metadata.TryGetValue(parentTable, out var parentMetadata))
                {
                    unreadable.Children.Add(new ImpactNode($"{parentTable} · Relationship metadata unavailable"));
                    continue;
                }

                foreach (var relationship in (parentMetadata.OneToManyRelationships ?? Array.Empty<OneToManyRelationshipMetadata>())
                    .Where(item => item.ReferencedEntity == parentTable && IsAssignCascade(item.CascadeConfiguration?.Assign))
                    .OrderBy(item => item.ReferencingEntity).ThenBy(item => item.SchemaName))
                {
                    token.ThrowIfCancellationRequested();
                    var childTable = relationship.ReferencingEntity;
                    var rule = relationship.CascadeConfiguration.Assign.Value;
                    var label = $"{(metadata.TryGetValue(childTable, out var child) ? TableName(child) : childTable)} · {RuleName(rule)}";
                    if (records == null)
                    {
                        var branch = new ImpactNode(label, relationship.SchemaName);
                        parent.Children.Add(branch);
                        if (!schemaTables.Add(childTable))
                            branch.Children.Add(new ImpactNode("Repeated table · select a record to follow actual links"));
                        else
                            pending.Enqueue((branch, childTable, null));
                        continue;
                    }

                    try
                    {
                        if (child == null) throw new InvalidOperationException("Related table metadata unavailable.");
                        var added = new List<Entity>();
                        foreach (var match in FindChildren(relationship, child, records, rule, token))
                        {
                            var key = (childTable, match.Id);
                            if (recordNodes.ContainsKey(key)) continue;
                            if (recordNodes.Count - 1 == ImpactRecordLimit)
                            {
                                root.IsTruncated = true;
                                root.IsPartial = unreadable.Children.Count > 0;
                                return root;
                            }

                            var lookup = match.GetAttributeValue<EntityReference>(relationship.ReferencingAttribute);
                            var childNode = new ImpactNode($"{RecordName(child, match)} ({DisplayName(child)})",
                                relationship.SchemaName);
                            recordNodes[(parentTable, lookup.Id)].Children.Add(childNode);
                            recordNodes.Add(key, childNode);
                            added.Add(match);
                        }
                        if (added.Count > 0) pending.Enqueue((null, childTable, added));
                    }
                    catch (System.ServiceModel.FaultException<OrganizationServiceFault> exception)
                    {
                        unreadable.Children.Add(new ImpactNode($"{label} · Couldn't read related records · {exception.Message}", relationship.SchemaName));
                    }
                    catch (InvalidOperationException exception)
                    {
                        unreadable.Children.Add(new ImpactNode($"{label} · {exception.Message}", relationship.SchemaName));
                    }
                }
            }

            if (record == null && root.Children.Count == 0 && unreadable.Children.Count == 0)
                root.Children.Add(new ImpactNode("No cascading Assign relationships"));
            root.IsPartial = unreadable.Children.Count > 0;
            if (record == null && root.IsPartial) root.Children.Add(unreadable);
            return root;
        }

        private IEnumerable<Entity> FindChildren(OneToManyRelationshipMetadata relationship, EntityMetadata child,
            IReadOnlyList<Entity> parents, CascadeType rule, CancellationToken token)
        {
            if (child.OwnershipType != OwnershipTypes.UserOwned && child.OwnershipType != OwnershipTypes.TeamOwned)
                yield break;

            var parentById = parents.ToDictionary(parent => parent.Id);
            var parentIds = parentById.Keys.ToArray();
            for (var offset = 0; offset < parentIds.Length; offset += 200)
            {
                var query = new QueryExpression(child.LogicalName)
                {
                    ColumnSet = new ColumnSet(child.PrimaryIdAttribute, relationship.ReferencingAttribute, "ownerid"),
                    PageInfo = new PagingInfo { Count = ImpactRecordLimit + 1, PageNumber = 1 }
                };
                if (!string.IsNullOrEmpty(child.PrimaryNameAttribute))
                    query.ColumnSet.AddColumn(child.PrimaryNameAttribute);
                query.AddOrder(child.PrimaryIdAttribute, OrderType.Ascending);
                query.Criteria.AddCondition(relationship.ReferencingAttribute, ConditionOperator.In,
                    parentIds.Skip(offset).Take(200).Cast<object>().ToArray());
                if (rule == CascadeType.Active)
                    query.Criteria.AddCondition("statecode", ConditionOperator.Equal, ActiveState(child));

                EntityCollection page;
                do
                {
                    token.ThrowIfCancellationRequested();
                    page = service.RetrieveMultiple(query);
                    foreach (var row in page.Entities)
                    {
                        var lookup = row.GetAttributeValue<EntityReference>(relationship.ReferencingAttribute);
                        if (lookup == null || lookup.LogicalName != relationship.ReferencedEntity ||
                            !parentById.TryGetValue(lookup.Id, out var parent)) continue;
                        if (rule == CascadeType.UserOwned && !HasSameOwner(parent, row)) continue;
                        yield return row;
                    }
                    query.PageInfo.PageNumber++;
                    query.PageInfo.PagingCookie = page.PagingCookie;
                } while (page.MoreRecords);
            }
        }

        private static bool HasSameOwner(Entity parent, Entity child)
        {
            var owner = parent.GetAttributeValue<EntityReference>("ownerid");
            var childOwner = child.GetAttributeValue<EntityReference>("ownerid");
            return owner != null && childOwner != null && owner.Id == childOwner.Id && owner.LogicalName == childOwner.LogicalName;
        }

        private static int ActiveState(EntityMetadata table)
        {
            switch (table.LogicalName)
            {
                case "quote": return 1;
                case "contract": return 2;
                case "appointment":
                case "serviceappointment":
                case "recurringappointmentmaster": return 3;
                default: return 0;
            }
        }

        private static bool IsAssignCascade(CascadeType? rule) =>
            rule == CascadeType.Cascade || rule == CascadeType.Active || rule == CascadeType.UserOwned;

        private static string RuleName(CascadeType rule) =>
            rule == CascadeType.Cascade ? "All" : rule == CascadeType.Active ? "Active only" : "Same owner";

        private static string DisplayName(EntityMetadata table) =>
            table.DisplayName?.UserLocalizedLabel?.Label ?? table.LogicalName;

        private static string TableName(EntityMetadata table) => $"{DisplayName(table)} ({table.LogicalName})";

        public static string RecordName(EntityMetadata table, Entity record) =>
            (string.IsNullOrEmpty(table.PrimaryNameAttribute) ? null : record.GetAttributeValue<string>(table.PrimaryNameAttribute))
            ?? record.Id.ToString();
    }

    internal sealed class ImpactNode
    {
        public ImpactNode(string text, string relationship = null)
        {
            Text = text;
            Relationship = relationship;
        }

        public string Text { get; }
        public bool IsPartial { get; set; }
        public bool IsTruncated { get; set; }
        public string Relationship { get; }
        public List<ImpactNode> Children { get; } = new List<ImpactNode>();
    }
}
