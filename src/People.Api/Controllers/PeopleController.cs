using Google.Protobuf;
using Microsoft.AspNetCore.Mvc;
using People.V1;
using RpcCode = Grpc.Core.StatusCode;

namespace People.Api.Controllers;

[ApiController]
[Route("rpc/people/[action]")]
[Consumes("application/protobuf")]
[RequestSizeLimit(64 * 1024)]
public sealed class PeopleController(PeopleRpc people, ILogger<PeopleController> logger) : ControllerBase
{
    [HttpPost]
    public Task<IActionResult> Create() => Call(CreatePersonRequest.Parser, people.CreateAsync);

    [HttpPost]
    public Task<IActionResult> Get() => Call(GetPersonRequest.Parser, people.GetAsync);

    [HttpPost]
    public Task<IActionResult> List() => Call(ListPeopleRequest.Parser, people.ListAsync);

    [HttpPost]
    public Task<IActionResult> Update() => Call(UpdatePersonRequest.Parser, people.UpdateAsync);

    [HttpPost]
    public Task<IActionResult> Delete() => Call(DeletePersonRequest.Parser, people.DeleteAsync);

    private async Task<IActionResult> Call<T, TResponse>(MessageParser<T> parser,
        Func<T, CancellationToken, Task<TResponse>> operation)
        where T : IMessage<T>
        where TResponse : IMessage
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, HttpContext.RequestAborted);
        HttpContext.RequestAborted.ThrowIfCancellationRequested();

        try
        {
            var request = parser.ParseFrom(body.ToArray());
            var response = await operation(request, HttpContext.RequestAborted);
            return File(response.ToByteArray(), "application/protobuf");
        }
        catch (InvalidProtocolBufferException)
        {
            return Failure(400, RpcCode.InvalidArgument, "Invalid Protobuf message.");
        }
        catch (Exception ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            var error = RpcFailure.From(ex, logger);
            var status = error.Code switch
            {
                RpcCode.InvalidArgument => 400,
                RpcCode.NotFound => 404,
                RpcCode.AlreadyExists or RpcCode.Aborted => 409,
                RpcCode.Unavailable => 503,
                _ => 500
            };
            return Failure(status, error.Code, error.Message, error.TraceId);
        }
    }

    private IActionResult Failure(int status, RpcCode code, string message, string? traceId = null)
    {
        Response.StatusCode = status;
        var error = new RpcError { Code = code.ToString(), Message = message, TraceId = traceId ?? "" };
        return File(error.ToByteArray(), "application/protobuf");
    }
}
