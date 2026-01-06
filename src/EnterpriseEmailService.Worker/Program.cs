using EnterpriseEmailService.Infrastructure;
using EnterpriseEmailService.Worker.Consumers;
using EnterpriseEmailService.Worker.Services;
using MassTransit;
using Amazon.SimpleEmail;

var builder = Host.CreateApplicationBuilder(args);

// Infrastructure
builder.Services.AddInfrastructure(builder.Configuration);

// Services
builder.Services.AddSingleton<IAmazonSimpleEmailService>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var accessKey = config["AWS:AccessKey"];
    var secretKey = config["AWS:SecretKey"];
    var region = Amazon.RegionEndpoint.GetBySystemName(config["AWS:Region"]);

    if (string.IsNullOrEmpty(accessKey) || string.IsNullOrEmpty(secretKey))
    {
         // Fallback to default credentials if not provided in config
         return new AmazonSimpleEmailServiceClient(region);
    }
    
    var credentials = new Amazon.Runtime.BasicAWSCredentials(accessKey, secretKey);
    return new AmazonSimpleEmailServiceClient(credentials, region);
});
builder.Services.AddSingleton<IEmailSender, SesEmailSender>();
builder.Services.AddHostedService<RescueService>();

// MassTransit
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();

    x.AddConsumer<SendEmailConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var host = builder.Configuration["RabbitMq:Host"] ?? "localhost";
        var vhost = builder.Configuration["RabbitMq:VirtualHost"] ?? "/";
        var user = builder.Configuration["RabbitMq:Username"] ?? "guest";
        var pass = builder.Configuration["RabbitMq:Password"] ?? "guest";

        cfg.Host(host, vhost, h =>
        {
            h.Username(user);
            h.Password(pass);
        });

        // Configure endpoints
        cfg.ConfigureEndpoints(context);
        
        // Manual config for consumer to set prefetch etc if needed
        // cfg.ReceiveEndpoint("send-email-queue", e => 
        // {
        //     e.ConfigureConsumer<SendEmailConsumer>(context);
        //     e.PrefetchCount = 10;
        // });
    });
});

var host = builder.Build();
host.Run();
