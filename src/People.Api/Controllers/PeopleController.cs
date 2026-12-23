using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using People.V1;
using RpcCode = Grpc.Core.StatusCode;

namespace People.Api.Controllers;

[ApiController]
[Route("rpc/people/[action]")]
[Consumes("application/protobuf")]
[RequestSizeLimit(64 * 1024)]
public sealed class PeopleController(PeopleOperations people) : ControllerBase
{
    [HttpPost]
    public Task<IActionResult> Create() => Call(CreatePersonRequest.Parser, people.Create);

    [HttpPost]
    public Task<IActionResult> Get() => Call(GetPersonRequest.Parser, people.Get);

    [HttpPost]
    public Task<IActionResult> List() => Call(ListPeopleRequest.Parser, people.List);

    [HttpPost]
    public Task<IActionResult> Update() => Call(UpdatePersonRequest.Parser, people.Update);

    [HttpPost]
    public Task<IActionResult> Delete() => Call(DeletePersonRequest.Parser, people.Delete);

    private async Task<IActionResult> Call<T>(MessageParser<T> parser, Func<T, IMessage> operation)
        where T : IMessage<T>
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, HttpContext.RequestAborted);
        HttpContext.RequestAborted.ThrowIfCancellationRequested();

        try
        {
            var request = parser.ParseFrom(body.ToArray());
            return File(operation(request).ToByteArray(), "application/protobuf");
        }
        catch (InvalidProtocolBufferException)
        {
            return Failure(400, RpcCode.InvalidArgument, "Invalid Protobuf message.");
        }
        catch (RpcException ex)
        {
            var status = ex.StatusCode switch
            {
                RpcCode.InvalidArgument => 400,
                RpcCode.NotFound => 404,
                RpcCode.AlreadyExists => 409,
                RpcCode.Unavailable => 503,
                _ => 500
            };
            return Failure(status, ex.StatusCode, ex.Status.Detail, ex.Trailers.GetValue("trace-id"));
        }
    }

    private IActionResult Failure(int status, RpcCode code, string message, string? traceId = null)
    {
        Response.StatusCode = status;
        var error = new RpcError { Code = code.ToString(), Message = message, TraceId = traceId ?? "" };
        return File(error.ToByteArray(), "application/protobuf");
    }
}
