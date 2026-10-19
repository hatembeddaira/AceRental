using AceRental.Application.Common.Mapping;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Reflection.Metadata;

namespace AceRental.Application;

public static class AutoMapperConfiguration
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
    
}
