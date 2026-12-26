using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Messaging.Publishing;
using Methi.Messaging.Rabbit;
using Methi.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Methi.Messaging;

/// <summary>What a service adds to send its outbox and to read its queue.</summary>
public static class MessagingSetup
{
    public static MessagingBuilder<TContext> AddMethiMessaging<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext
    {
        builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection(RabbitOptions.Section));
        builder.Services.AddSingleton<RabbitConnection>();
        builder.Services.AddHostedService<OutboxPublisher<TContext>>();
        AddReadiness<TContext>(builder.Services);
        return new MessagingBuilder<TContext>(builder.Services);
    }

    // A service is ready when it can reach its database and the broker.
    private static void AddReadiness<TContext>(IServiceCollection services)
        where TContext : DbContext
    {
        services.AddHealthChecks()
            .AddDbContextCheck<TContext>(tags: [ServiceDefaultsExtensions.ReadyTag])
            .AddCheck<RabbitHealthCheck>("rabbitmq", tags: [ServiceDefaultsExtensions.ReadyTag]);
        // Without a limit, the retries would keep a probe waiting long after it has given up.
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            foreach (var check in options.Registrations)
            {
                check.Timeout = TimeSpan.FromSeconds(3);
            }
        });
    }
}

public sealed class MessagingBuilder<TContext>(IServiceCollection services)
    where TContext : DbContext
{
    private readonly List<MessageDispatcher> _dispatchers = [];

    /// <summary>Reads one queue. Add its handlers with <see cref="Handle{TMessage, THandler}"/>.</summary>
    public MessagingBuilder<TContext> Consume(string queue)
    {
        services.AddSingleton(new ConsumedQueue(queue, _dispatchers));
        services.AddHostedService<QueueConsumer>();
        return this;
    }

    public MessagingBuilder<TContext> Handle<TMessage, THandler>()
        where TMessage : IMessage
        where THandler : class, IMessageHandler<TMessage>
    {
        _dispatchers.Add(new MessageDispatcher<TMessage, TContext>());
        services.AddScoped<IMessageHandler<TMessage>, THandler>();
        return this;
    }
}
