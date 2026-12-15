using SportsCenterManagement.Infrastructure.Payments.SePay;
using System.Security.Claims;


using System.IdentityModel.Tokens.Jwt;


using System.Text;


using Microsoft.AspNetCore.Authentication.JwtBearer;


using Microsoft.AspNetCore.Authorization;


using Microsoft.AspNetCore.Identity;


using Microsoft.AspNetCore.Mvc;


using Microsoft.EntityFrameworkCore;


using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;


using SportsCenterManagement.Api.Configurations;


using SportsCenterManagement.Api.Middleware;


using SportsCenterManagement.Application.Contracts.Auth;


using SportsCenterManagement.Application.Interfaces;


using SportsCenterManagement.Domain.Authorization;


using SportsCenterManagement.Infrastructure.Ai;

using SportsCenterManagement.Infrastructure.Attendances;


using SportsCenterManagement.Infrastructure.Audit;


using SportsCenterManagement.Infrastructure.Bookings;


using SportsCenterManagement.Infrastructure.CheckIns;


using SportsCenterManagement.Infrastructure.Coaches;


using SportsCenterManagement.Infrastructure.Employees;


using SportsCenterManagement.Infrastructure.Members;


using SportsCenterManagement.Infrastructure.Memberships;


using SportsCenterManagement.Infrastructure.Plans;


using SportsCenterManagement.Infrastructure.PT;


using SportsCenterManagement.Infrastructure.Reports;


using SportsCenterManagement.Infrastructure.Roles;


using SportsCenterManagement.Infrastructure.Scheduling;


using SportsCenterManagement.Infrastructure.Support;


using SportsCenterManagement.Infrastructure.Workout;


using SportsCenterManagement.Infrastructure.Exercises;


using SportsCenterManagement.Infrastructure.Identity;


using SportsCenterManagement.Infrastructure.Notifications;


using SportsCenterManagement.Infrastructure.Payments;


using SportsCenterManagement.Infrastructure.Persistence;


using SportsCenterManagement.Infrastructure.Persistence.Seed;





var builder = WebApplication.CreateBuilder(args);





builder.Services


    .AddControllers(options => options.Filters.Add<SportsCenterManagement.Api.Filters.SuccessEnvelopeFilter>())


    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter()));


builder.Services.AddProblemDetails();
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = context =>
{
    var problem = new ValidationProblemDetails(context.ModelState)
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "Validation failed",
        Instance = context.HttpContext.Request.Path,
    };
    problem.Extensions["code"] = "VALIDATION_ERROR";
    problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    return new BadRequestObjectResult(problem);
});





var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()


    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];


builder.Services.AddCors(options => options.AddPolicy(


    "Frontend",


    policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));


builder.Services.AddApiRateLimiting(builder.Configuration);





var connectionString = builder.Configuration.GetConnectionString("SportsCenterManagement")


    ?? throw new InvalidOperationException("ConnectionStrings:SportsCenterManagement must be configured.");


builder.Services.AddDbContext<SportsCenterDbContext>(options => options.UseSqlServer(connectionString));





builder.Services


    .AddIdentityCore<ApplicationUser>(options =>


    {


        options.SignIn.RequireConfirmedEmail = true;


        options.Lockout.AllowedForNewUsers = true;


        options.Lockout.MaxFailedAccessAttempts = 5;


        options.Password.RequiredLength = 8;


        options.Password.RequireDigit = true;


        options.Password.RequireLowercase = true;


        options.Password.RequireUppercase = true;


        options.Password.RequireNonAlphanumeric = false;


    })


    .AddRoles<IdentityRole>()


    .AddSignInManager()


    .AddEntityFrameworkStores<SportsCenterDbContext>()


    .AddDefaultTokenProviders();





builder.Services


    .AddOptions<JwtOptions>()


    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))


    .ValidateDataAnnotations()


    .Validate(options => Encoding.UTF8.GetByteCount(options.SigningKey) >= 32,


        "Jwt:SigningKey must be at least 32 bytes.")


    .ValidateOnStart();





var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()


    ?? throw new InvalidOperationException("Jwt configuration must be configured.");


jwtOptions.EnsureValid();


var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));





builder.Services


    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)


    .AddJwtBearer(options =>


    {


        options.Events = new JwtBearerEvents { OnTokenValidated = LiveAccountTokenValidation.ValidateAsync };
        options.TokenValidationParameters = new TokenValidationParameters


        {


            ValidateIssuer = true,


            ValidIssuer = jwtOptions.Issuer,


            ValidateAudience = true,


            ValidAudience = jwtOptions.Audience,


            ValidateIssuerSigningKey = true,


            IssuerSigningKey = signingKey,


            ValidateLifetime = true,


            ClockSkew = TimeSpan.Zero,


            NameClaimType = JwtRegisteredClaimNames.UniqueName,


            RoleClaimType = ClaimTypes.Role,


        };


    });


builder.Services.AddAuthorization(options =>


{


    options.FallbackPolicy = new AuthorizationPolicyBuilder()


        .RequireAuthenticatedUser()


        .Build();


    options.AddPolicy(


        AuthorizationPolicies.AccountAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.MemberAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Receptionist));


    options.AddPolicy(


        AuthorizationPolicies.MemberBlocking,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.EmployeeAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.MembershipAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Receptionist));


    options.AddPolicy(


        AuthorizationPolicies.PlanAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.ScheduleAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.ExerciseAdministration,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.WorkoutPlanAdministration,


        policy => policy.RequireRole(BusinessRoles.Coach));


    options.AddPolicy(


        AuthorizationPolicies.PaymentOperations,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Receptionist));


    options.AddPolicy(


        AuthorizationPolicies.ReportAccess,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


    options.AddPolicy(


        AuthorizationPolicies.CoachReportAccess,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Coach));


    options.AddPolicy(


        AuthorizationPolicies.SupportRequestStaff,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Receptionist));


    options.AddPolicy(


        AuthorizationPolicies.FrontDeskOperations,


        policy => policy.RequireRole(BusinessRoles.CenterManager, BusinessRoles.Receptionist));


    options.AddPolicy(


        AuthorizationPolicies.AuditLogRead,


        policy => policy.RequireRole(BusinessRoles.CenterManager));


});





builder.Services.AddScoped<IAuthService, IdentityAuthService>();


builder.Services.AddScoped<IAccountService, IdentityAccountService>();


builder.Services.AddSingleton<JwtTokenIssuer>();


builder.Services.AddScoped<RefreshTokenService>();


builder.Services.AddScoped<AuditWriter>();


builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IMemberProfileChangeService, MemberProfileChangeService>();


builder.Services.AddScoped<IEmployeeService, EmployeeService>();


builder.Services.AddScoped<IPlanService, PlanService>();


builder.Services.AddScoped<IMembershipService, MembershipService>();
builder.Services.AddScoped<ICashMembershipOperations, CashMembershipOperations>();
builder.Services.AddScoped<IMembershipPurchaseService, MembershipPurchaseService>();


builder.Services.AddScoped<ISportService, SportService>();
builder.Services.AddScoped<IRoomService, RoomService>();


builder.Services.AddScoped<IClassService, ClassService>();


builder.Services.AddScoped<IClassSessionService, ClassSessionService>();


builder.Services.AddScoped<IBookingService, BookingService>();


builder.Services.AddScoped<IPtSessionService, PtSessionService>();


builder.Services.AddScoped<IAttendanceService, AttendanceService>();


builder.Services.AddScoped<ICheckInService, CheckInService>();


builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();


builder.Services.AddMemoryCache();


builder.Services.AddScoped<IExerciseService, ExerciseService>();


builder.Services.AddScoped<IWorkoutPlanService, WorkoutPlanService>();


builder.Services.AddScoped<IWorkoutResultService, WorkoutResultService>();


builder.Services.AddScoped<IdempotencyStore>();


builder.Services.AddScoped<IOrderService, OrderService>();


builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddSingleton<PaymentStatusNotifier>();
builder.Services.AddOptions<SePayOptions>().Bind(builder.Configuration.GetSection("SePay")).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<SePayOptions>, SePayOptionsValidator>();
builder.Services.AddSingleton<SePaySignatureValidator>();
builder.Services.AddScoped<ISePayPaymentService, SePayPaymentService>();
builder.Services.AddScoped<SePayPaymentExpiry>();
builder.Services.AddHostedService<SePayPaymentExpiryWorker>();


builder.Services.AddScoped<ICoachDirectoryService, CoachDirectoryService>();


    builder.Services.AddScoped<IReportService, ReportService>();


builder.Services.AddScoped<NotificationPublisher>();


builder.Services.AddScoped<INotificationService, NotificationService>();


builder.Services.AddScoped<ISupportRequestService, SupportRequestService>();


builder.Services.AddScoped<IAuditLogService, AuditLogService>();

builder.Services
    .AddOptions<AiOptions>()
    .Bind(builder.Configuration.GetSection(AiOptions.SectionName));

builder.Services.AddSingleton<AiRequestThrottle>();
builder.Services.AddHttpClient<IAiChatClient, GroqChatClient>((provider, client) =>
{
    var ai = provider.GetRequiredService<IOptions<AiOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(ai.TimeoutSeconds, 3, 60));
});
builder.Services.AddScoped<IAiAssistantService, AiAssistantService>();


builder.Services.AddHostedService<MembershipExpiryWorker>();





builder.Services


    .AddOptions<PasswordResetOptions>()


    .Bind(builder.Configuration.GetSection(PasswordResetOptions.SectionName))


    .ValidateDataAnnotations()


    .ValidateOnStart();





var passwordResetOptions = builder.Configuration.GetSection(PasswordResetOptions.SectionName).Get<PasswordResetOptions>()


    ?? new PasswordResetOptions();


builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>


    options.TokenLifespan = TimeSpan.FromMinutes(passwordResetOptions.TokenMinutes));


builder.Services.AddSingleton<LoggingEmailSender>();

builder.Services.AddHttpClient();

builder.Services

    .AddOptions<EmailOptions>()

    .Bind(builder.Configuration.GetSection(EmailOptions.SectionName));


builder.Services


    .AddOptions<SmtpOptions>()


    .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName));


builder.Services.AddScoped<IEmailSender>(provider =>


{


    // HTTPS email works on hosts that block outbound SMTP, such as Render free web services.

    var email = provider.GetRequiredService<IOptions<EmailOptions>>().Value;

    if (!string.IsNullOrWhiteSpace(email.MailjetApiKey) && !string.IsNullOrWhiteSpace(email.MailjetSecretKey)
        && !string.IsNullOrWhiteSpace(email.FromEmail))

    {

        return new MailjetEmailSender(

            provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(MailjetEmailSender)),

            email,

            provider.GetRequiredService<ILogger<MailjetEmailSender>>());

    }

    var smtp = provider.GetRequiredService<IOptions<SmtpOptions>>().Value;


    return string.IsNullOrWhiteSpace(smtp.Host)


        ? provider.GetRequiredService<LoggingEmailSender>()


        : new SmtpEmailSender(smtp, provider.GetRequiredService<ILogger<SmtpEmailSender>>());


});





builder.Services


    .AddOptions<SeedOptions>()


    .Bind(builder.Configuration.GetSection(SeedOptions.SectionName))


    .ValidateDataAnnotations()


    .Validate(options => !options.Enabled


            || (!string.IsNullOrWhiteSpace(options.AdminEmail) && !string.IsNullOrWhiteSpace(options.AdminPassword)),


        "Seed:AdminEmail and Seed:AdminPassword are required when Seed:Enabled is true.")


    .ValidateOnStart();


builder.Services.AddScoped<DatabaseSeeder>();


builder.Services.AddEndpointsApiExplorer();


builder.Services.AddSwaggerGen(options =>


{
    options.OperationFilter<SuccessEnvelopeOperationFilter>();


    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme


    {


        Type = SecuritySchemeType.Http,


        Scheme = "bearer",


        BearerFormat = "JWT",


        Description = "Paste only the JWT access token.",


    });


    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement


    {


        [new OpenApiSecuritySchemeReference("Bearer", document, null)] = [],


    });


});





var app = builder.Build();





using (var seedingScope = app.Services.CreateScope())


{


    await seedingScope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();


}





app.UseMiddleware<ExceptionHandlingMiddleware>();


app.UseStatusCodePages(async statusCodeContext =>


{


    var response = statusCodeContext.HttpContext.Response;


    var problem = new ProblemDetails


    {


        Status = response.StatusCode,


        Title = response.StatusCode switch


        {


            StatusCodes.Status401Unauthorized => "Authentication is required.",


            StatusCodes.Status403Forbidden => "You are not allowed to perform this action.",


            StatusCodes.Status404NotFound => "The requested resource was not found.",


            StatusCodes.Status429TooManyRequests => "Too many requests. Try again later.",


            _ => "The request could not be completed.",


        },


                Instance = statusCodeContext.HttpContext.Request.Path,
    };
    problem.Extensions["traceId"] = statusCodeContext.HttpContext.TraceIdentifier;

    // Chapter 25.1: a bare 401/403 comes from the JWT middleware, so attach its business code.
    if (response.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
    {
        problem.Extensions["code"] = response.StatusCode == StatusCodes.Status401Unauthorized
            ? AuthErrorCodes.TokenExpired
            : AuthErrorCodes.Forbidden;
    }





    await response.WriteAsJsonAsync(


        problem,


        options: null,


        contentType: "application/problem+json",


        cancellationToken: statusCodeContext.HttpContext.RequestAborted);


});





if (app.Environment.IsDevelopment())


{


    app.UseSwagger();


    app.UseSwaggerUI();


}





app.UseCors("Frontend");


if (builder.Configuration.GetValue("HttpsRedirection:Enabled", true))


{


    app.UseHttpsRedirection();


}


app.UseRateLimiter();


app.UseAuthentication();


app.UseAuthorization();


app.UseMiddleware<ModulePermissionMiddleware>();


app.MapControllers();





app.Run();





public partial class Program;


