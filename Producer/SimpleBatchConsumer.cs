using Contracts;
using MassTransit;

namespace Producer;

public class SimpleBatchConsumer(ILogger<SimpleBatchConsumer> logger) : IConsumer<Batch<SimpleMessage>>
{
    public async Task Consume(ConsumeContext<Batch<SimpleMessage>> context)
    {
        logger.LogInformation("Received batch of {Count} messages", context.Message.Length);
        throw CreateTestException(4);
    }

    static AggregateException CreateTestException(int value = 10)
    {
        var inners = Enumerable.Range(0, value).Select(i => new Exception(new string('x', 1000))).ToArray();

        return new AggregateException("This is a test AggregateException", inners);
    }
}
