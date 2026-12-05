using System;
using System.Linq;
using System.Reflection;
using Guts.Application.Captcha;
using Guts.Application.Communication;
using Guts.Application.Repositories;
using Guts.Application.Security;
using Guts.Application.Services;
using Guts.Infrastructure.Repositories;
using Guts.Domain.CourseAggregate;
using Guts.Domain.RoleAggregate;
using Guts.Domain.UserAggregate;
using Guts.Infrastructure;
using Guts.Infrastructure.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Guts.Bootstrapper;

public static class StartUpExtensions
{
    public static void AddDomainLayerServices(this IServiceCollection services)
    {
        Assembly domainAssembly = typeof(Course).Assembly;

        //register domain factories
        services.RegisterTypesWhoseNameEndsWith("Factory", domainAssembly, ServiceLifetime.Singleton);
        services.RegisterTypesWhoseNameEndsWith("Calculator", domainAssembly, ServiceLifetime.Singleton);
    }

    public static void AddInfrastructureLayerServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FileLoggerOptions>(configuration.GetSection("Logging:FileLogger"));

        services.AddDbContext<GutsContext>(options =>
        {
            options
                .UseLoggerFactory(
                    LoggerFactory.Create(builder =>
                    {
                        builder.AddFilter((category, level) =>
                            category == DbLoggerCategory.Database.Command.Name && level == LogLevel.Information);
                        builder.AddDebug();
                    }))
                .UseSqlServer(configuration.GetConnectionString("GutsDatabase"), sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly("Guts.Infrastructure");
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 15,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorNumbersToAdd: null);
                });

#if DEBUG
            options.EnableSensitiveDataLogging(true);
#endif
        });

        services.AddIdentity<User, Role>(options =>
            {
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.MaxFailedAccessAttempts = 8;
                options.Lockout.AllowedForNewUsers = true;

                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequiredLength = 8;

                options.SignIn.RequireConfirmedEmail = true;
                options.SignIn.RequireConfirmedPhoneNumber = false;
            })
            .AddEntityFrameworkStores<GutsContext>()
            .AddDefaultTokenProviders();

        Assembly dataAssembly = typeof(CourseDbRepository).Assembly;

        //register repositories
        services.RegisterTypesWhoseNameEndsWith("Repository", dataAssembly, ServiceLifetime.Scoped);
    }

    public static void AddApplicationLayerServices(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly applicationAssembly = typeof(CourseService).Assembly;

        //register converters
        services.RegisterTypesWhoseNameEndsWith("Converter", applicationAssembly, ServiceLifetime.Singleton);

        //register services
        services.RegisterTypesWhoseNameEndsWith("Service", applicationAssembly, ServiceLifetime.Scoped);

        services.AddScoped<ILoginSessionService>(provider =>
        {
            bool enforceClientIpMatch = configuration.GetValue("LoginSession:EnforceClientIpMatch", false);
            return new LoginSessionService(
                provider.GetRequiredService<ILoginSesssionRepository>(),
                enforceClientIpMatch);
        });

        services.AddScoped<IHttpClient, HttpClientAdapter>();
        services.AddScoped<ICaptchaValidator>(provider =>
        {
            var captchaSection = configuration.GetSection("Captcha");
            var secret = captchaSection.GetValue<string>("secret");
            var validationUrl = captchaSection.GetValue<string>("validationUrl");
            return new GoogleCaptchaValidator(
                validationUrl,
                secret,
                provider.GetService<IHttpClient>(),
                provider.GetService<ILogger<GoogleCaptchaValidator>>());
        });

        services.AddScoped<ISmtpClient>(provider =>
        {
            var mailSection = configuration.GetSection("Mail");
            var smtpHost = mailSection.GetValue<string>("host");
            var port = mailSection.GetValue<int>("port");
            var fromEmail = mailSection.GetValue<string>("from");
            var password = mailSection.GetValue<string>("password");
            return new SmtpClientAdapter(smtpHost, port, fromEmail, password);
        });

        services.AddScoped<IMailSender>(provider =>
        {
            var mailSection = configuration.GetSection("Mail");
            var fromEmail = mailSection.GetValue<string>("from");
            var webAppBaseUrl = mailSection.GetValue<string>("webappbaseurl");
            return new MailSender(provider.GetService<ISmtpClient>(), fromEmail, webAppBaseUrl);
        });

        services.AddScoped<IMailThrottler>(provider =>
        {
            var mailSection = configuration.GetSection("Mail");
            var delayInSeconds = mailSection.GetValue<int?>("ThrottleDelayInSeconds") ?? 1;
            return new MailThrottler(TimeSpan.FromSeconds(delayInSeconds));
        });

        services.AddSingleton<ITokenAccessPassFactory>(provider =>
        {
            var tokenSection = configuration.GetSection("Tokens");
            var key = tokenSection.GetValue<string>("Key");
            var issuer = tokenSection.GetValue<string>("Issuer");
            var audience = tokenSection.GetValue<string>("Audience");
            var expirationTimeInMinutes = tokenSection.GetValue<int>("ExpirationTimeInMinutes");

            return new JwtSecurityTokenAccessPassFactory(key, issuer, audience, expirationTimeInMinutes);
        });
    }

    private static void RegisterTypesWhoseNameEndsWith(this IServiceCollection services, string classAndInterfaceNameEndsWith,
        Assembly targetAssembly,
        ServiceLifetime lifetime)
    {
        var registrations = from type in targetAssembly.GetTypes()
            where type.Name.EndsWith(classAndInterfaceNameEndsWith)
                  && type.GetInterfaces().Length > 0
                  && !type.IsInterface
            select new { ServiceType = type.GetInterfaces().First(i => i.Name.EndsWith(classAndInterfaceNameEndsWith)), ImplementationType = type };

        foreach (var registration in registrations)
        {
            services.Add(new ServiceDescriptor(registration.ServiceType, registration.ImplementationType, lifetime));
        }
    }
}