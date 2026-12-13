using System.Reflection;

namespace SddWiki.Api.Common.Endpoints;

/// <summary>One per feature area: maps its route group and the slices' endpoints.</summary>
public interface IEndpointGroup
{
    void Map(IEndpointRouteBuilder app);
}

public static class EndpointGroups
{
    extension(IEndpointRouteBuilder app)
    {
        /// <summary>Maps every <see cref="IEndpointGroup"/> in the assembly - a new area does not change Program.cs.</summary>
        public void MapEndpoints()
        {
            var groups = Assembly
                .GetExecutingAssembly()
                .GetTypes()
                .Where(t => t.IsAssignableTo(typeof(IEndpointGroup)) && t is { IsInterface: false, IsAbstract: false })
                .Select(t => (IEndpointGroup)Activator.CreateInstance(t)!);
            foreach (var group in groups)
                group.Map(app);
        }
    }
}
