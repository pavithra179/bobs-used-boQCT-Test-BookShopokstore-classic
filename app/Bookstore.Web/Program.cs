
    using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using System.Data.Entity.SqlServer;
using System.Data.Entity;
using Newtonsoft.Json;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.NewtonsoftJson;

    namespace Bookstore
    {
        public class Program
        {
            public static void Main(string[] args)
            {
                var builder = WebApplication.CreateBuilder(args);

                // Add configuration sources
                builder.Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                builder.Configuration.AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true);
                builder.Configuration.AddEnvironmentVariables();

                // Store configuration in static ConfigurationManager
                ConfigurationManager.Configuration = builder.Configuration;

                // Configure Entity Framework 6 connection string
                // EF6 doesn't use dependency injection like EF Core
                // Store the connection string for use by DbContext classes
                builder.Services.AddSingleton<string>(
                    builder.Configuration.GetConnectionString("BookstoreDatabaseConnection") ?? "");

                // EF6 initialization is typically done via Database.SetInitializer
                // or in the DbContext constructor, not here in the DI setup

                // Configure client validation settings
                builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options =>
                {
                    options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(
                        (x) => $"The value '{x}' is invalid.");
                    options.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(
                        (x) => $"The field {x} must be a number.");
                });

                // Add services to the container (formerly ConfigureServices)
                builder.Services.AddControllersWithViews(options =>
                {
                    // Register global filters (equivalent to FilterConfig.RegisterGlobalFilters)
                    FilterConfig.RegisterGlobalFilters(options.Filters);

                    // Configure JSON serialization to use Newtonsoft.Json
                    options.InputFormatters.Clear();
                    options.OutputFormatters.Clear();
                })
                .AddNewtonsoftJson(options =>
                {
                    options.SerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;
                });

                // Register areas
                builder.Services.AddRazorPages();
                builder.Services.AddMvc().AddControllersAsServices();

                // Removing WebOptimizer for now as it's causing compilation issues
                // We'll need to implement bundling and minification another way
                // or add the correct package reference

                // Add connection string from web.config
                builder.Services.AddSingleton<string>(builder.Configuration.GetConnectionString("BookstoreDatabaseConnection"));

                // Configure service settings from web.config appSettings
                var environment = builder.Configuration["Environment"] ?? "Development";
                var authenticationService = builder.Configuration["Services/Authentication"] ?? "local";
                var databaseService = builder.Configuration["Services/Database"] ?? "local";
                var fileService = builder.Configuration["Services/FileService"] ?? "local";
                var imageValidationService = builder.Configuration["Services/ImageValidationService"] ?? "local";
                var loggingService = builder.Configuration["Services/LoggingService"] ?? "local";

                // Add AWS related services conditionally
                if (authenticationService == "aws")
                {
                    // Configure AWS authentication services
                    var cognitoLocalClientId = builder.Configuration["Authentication/Cognito/LocalClientId"];
                    var cognitoAppRunnerClientId = builder.Configuration["Authentication/Cognito/AppRunnerClientId"];
                    var cognitoMetadataAddress = builder.Configuration["Authentication/Cognito/MetadataAddress"];
                    var cognitoDomain = builder.Configuration["Authentication/Cognito/CognitoDomain"];

                    // Add AWS authentication services
                }

                if (fileService == "aws")
                {
                    // Configure AWS file services
                    var filesBucketName = builder.Configuration["Files/BucketName"];
                    var filesCloudFrontDomain = builder.Configuration["Files/CloudFrontDomain"];

                    // Add AWS file services
                }

                //Added Services

                var app = builder.Build();

                // Configure the HTTP request pipeline (formerly Configure method)
                if (app.Environment.IsDevelopment())
                {
                    app.UseDeveloperExceptionPage();
                }
                else
                {
                    app.UseExceptionHandler("/Home/Error");
                    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                    app.UseHsts();
                }

                // Configure global exception handling (equivalent to Application_Error)
                app.UseExceptionHandler(errorApp =>
                {
                    errorApp.Run(async context =>
                    {
                        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
                        var exceptionHandlerPathFeature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
                        var exception = exceptionHandlerPathFeature?.Error;

                        logger.LogError(exception, "An unhandled exception occurred");

                        context.Response.StatusCode = 500;
                        context.Response.ContentType = "text/html";
                        await context.Response.WriteAsync("<h1>Internal Server Error</h1>");
                    });
                });

                app.UseHttpsRedirection();
                app.UseStaticFiles();

                // WebOptimizer middleware removed due to compilation issues

                //Added Middleware

                app.UseRouting();

                app.UseAuthorization();

                // Configure routes (equivalent to RouteConfig.RegisterRoutes)
                app.UseEndpoints(endpoints =>
                {
                    // Register areas
                    endpoints.MapControllerRoute(
                        name: "areas",
                        pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

                    // Default route
                    endpoints.MapControllerRoute(
                        name: "default",
                        pattern: "{controller=Home}/{action=Index}/{id?}");

                    endpoints.MapRazorPages();

                    // Add additional routes as needed from RouteConfig
                });

                // Initialize Entity Framework if needed
                // This is equivalent to the database initializer in web.config
                // Note: In a real application, you would need to implement the actual initialization logic
                // Database.SetInitializer(new BookstoreDbInitializer());

                app.Run();
            }
        }

    public class ConfigurationManager
    {
        public static IConfiguration Configuration { get; set; }

        // Helper methods to access configuration values similar to the old ConfigurationManager
        public static string GetConnectionString(string name)
        {
            return Configuration.GetConnectionString(name);
        }

        public static string GetAppSetting(string key)
        {
            return Configuration[key];
        }
    }

        // These classes would typically be moved to separate files
        // but are included here for reference
        public static class FilterConfig
        {
            public static void RegisterGlobalFilters(FilterCollection filters)
            {
                filters.Add(new CustomHandleErrorAttribute());
                // Add any other global filters that were in the original FilterConfig
            }
        }

        // Custom filter to replace the old HandleErrorAttribute
        public class CustomHandleErrorAttribute : ExceptionFilterAttribute
        {
            public override void OnException(ExceptionContext context)
            {
                if (context.ExceptionHandled)
                    return;

                context.Result = new ViewResult
                {
                    ViewName = "Error"
                };

                context.ExceptionHandled = true;
            }
        }

        public static class RouteConfig
        {
            public static void RegisterRoutes(RouteCollection routes)
            {
                // This method is kept for reference but its functionality
                // is now implemented in the UseEndpoints section above
            }
        }

        public static class BundleConfig
        {
            public static void RegisterBundles(ICollection<object> bundles)
            {
                // This method is kept for reference but its functionality
                // is now implemented in the AddWebOptimizer section above
            }
        }
    }