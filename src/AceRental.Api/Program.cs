using AceRental.Api.Configuration.OData;
using AceRental.Api.Configuration.Swagger;
using AceRental.Api.Controllers.v1;
using AceRental.Api.Extensions;
using AceRental.Application;
using AceRental.Domain.Common;
using AceRental.Infrastructure.Persistence;
using AceRental.Infrastructure.Persistence.Repositories;
using AceRental.Infrastructure.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OData.ModelBuilder;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Reflection.Metadata;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    DatabaseProvider.Configure(options, builder.Configuration, builder.Environment.IsDevelopment()));
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(AutoMapperConfiguration).Assembly);
});



builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
builder.Services.AddSwaggerGen(options =>
{
    // // c.SwaggerDoc("v1", new OpenApiInfo { Title = "AceRental API", Version = "v1" });

    // // Indispensable pour éviter que Swagger ne liste "key" deux fois
    // options.OperationFilter<ODataKeyOperationFilter>();
    // options.DocumentFilter<ODataRouteFilter>();
    options.OperationFilter<ODataQueryOptionsFilter>();
    // // Ce filtre permet de nettoyer les paramètres OData dans Swagger
    // options.ResolveConflictingActions(apiDescriptions =>
    // {
    //     // On essaie de trouver une route qui contient les parenthèses OData
    //     var odataRoute = apiDescriptions.FirstOrDefault(a => a.RelativePath != null && a.RelativePath.Contains("("));

    //     // Si on en trouve une, on la prend, sinon on prend la première disponible
    //     return odataRoute ?? apiDescriptions.First();
    // });

    // // Optionnel : Pour que Swagger comprenne que {key} est dans le path et non en query
    // c.CustomSchemaIds(type => type.FullName);
    options.OperationFilter<SwaggerDefaultValues>();

    // options.AddSecurityDefinition("JWT", new OpenApiSecurityScheme
    // {
    //     Description = "JWT Authorization header using the Bearer scheme.\r\n\r\n " +
    //         "Enter 'Bearer' [space] and then your token in the text input below.\r\n\r\nExample: \"Bearer 12345abcdef\"",
    //     Name = "Authorization",
    //     In = ParameterLocation.Header,
    //     Type = SecuritySchemeType.ApiKey,
    //     Scheme = "Bearer",
    // });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme.\r\n\r\n " +
            "Enter your token in the text input below.\r\n\r\nExample: \"12345abcdef\"",
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
// Envoi d'e-mails (devis…) : section "Smtp" ; le mot de passe va dans les secrets utilisateur, pas dans appsettings.
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddCors(opt =>
{
    opt.AddPolicy("alloworigins", builder =>
    {
        // TODO: restreindre aux origines autorisées en production
        builder.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

builder.Services.AddProblemDetails();
// builder.Services.AddOpenApi();
builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
//builder.Services.AddApplicationAutoMapper();
builder.Services.AddControllers()
.AddJsonOptions(options =>
    {
        // Ignore les boucles circulaires au lieu de générer une exception
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.WriteIndented = true;
        // Les enums sont acceptés en texte ("Son", "Transport"), comme l'API OData les renvoie, ou en nombre.
        // Sans ce convertisseur, une valeur texte rend le corps illisible et la commande arrive à null.
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    })
.AddOData(opt =>
    {
        opt.Count();
        opt.Filter();
        opt.OrderBy();
        opt.Expand();
        opt.Select();
        opt.SetMaxTop(null).Expand();
        opt.RouteOptions.EnableControllerNameCaseInsensitive = true;
        opt.RouteOptions.EnableKeyAsSegment = false;
        opt.RouteOptions.EnableActionNameCaseInsensitive = true;
        opt.RouteOptions.EnablePropertyNameCaseInsensitive = true;
        opt.EnableNoDollarQueryOptions = false;
        opt.RouteOptions.EnableKeyInParenthesis = true;
        opt.RouteOptions.EnableNonParenthesisForEmptyParameterFunction = true;
        opt.RouteOptions.EnableQualifiedOperationCall = false;
        opt.RouteOptions.EnableUnqualifiedOperationCall = true;
        // On passe la version dynamiquement au MasterModel
        // opt.AddRouteComponents("api/v{version:apiVersion}", ODataMainConfiguration.GetMasterEdmModel(new ApiVersion(1, 0)));
        opt.AddRouteComponents("api/v1", ODataMainConfiguration.GetMasterEdmModel(new ApiVersion(1, 0)));
    });

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.Policies.Sunset(0.9)
                    .Effective(DateTimeOffset.Now.AddDays(60))
                    .Link("policy.html")
                        .Title("Versioning Policy")
                        .Type("text/html");
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // AuthServer (OpenIddict) : client Angular "webapp-ace-rental", scope "api".
        // Authority = URL jointe par l'API ; Issuer = URL publique émettrice des tokens (peut différer sous Docker).
        var authority = builder.Configuration["Authentication:Authority"]!.TrimEnd('/');
        var issuer = (builder.Configuration["Authentication:Issuer"] ?? authority).TrimEnd('/');
        options.Authority = authority;
        options.RequireHttpsMetadata = builder.Configuration.GetValue<bool>("Authentication:RequireHttpsMetadata");

        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            authority + "/.well-known/openid-configuration",
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever { RequireHttps = options.RequireHttpsMetadata });
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = new[] { issuer, issuer + "/" },
            ValidateAudience = false,
            ValidateLifetime = true,
            NameClaimType = "name",
            RoleClaimType = "role"
        };
        
        // ASTUCE : Ajoute ces events pour voir L'ERREUR EXACTE dans tes logs Docker
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine($"Auth failed: {context.Exception.Message}");
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// Les endpoints newsletter sont publics : on limite le débit par adresse IP pour éviter les abus.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(NewsletterController.RateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddScoped<IReservationEquipmentsRepository, ReservationEquipmentsRepository>();


var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    try
    {
        if (db.Database.IsSqlite())
        {
            db.Database.EnsureCreated();
        }
        var canConnect = db.Database.CanConnect();

        Console.WriteLine(
            $"Connexion {db.Database.ProviderName} : {canConnect}");
    }
    catch (Exception ex)
    {
        Console.WriteLine(ex.ToString());
    }
}
app.UseGlobalExceptionHandler();
if (app.Environment.IsDevelopment())
{
    // app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        var descriptions = app.DescribeApiVersions();
        foreach (var description in descriptions)
        {
            var url = $"/swagger/{description.GroupName}/swagger.json";
            var name = description.GroupName.ToUpperInvariant();
            options.SwaggerEndpoint(url, name);
        }
    });
}

app.UseHttpsRedirection();
app.UseCors("alloworigins");
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

//using (var scope = app.Services.CreateScope())
//{
//    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
//    db.Database.Migrate(); // Ceci applique les migrations automatiquement au démarrage
//}

app.Run();
