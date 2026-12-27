using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using EmptyMessage = Google.Protobuf.WellKnownTypes.Empty;
using RpcCode = Grpc.Core.StatusCode;

namespace SimpleCrud.Controllers;

[ApiController]
[Route("rpc/people/[action]")]
[Consumes("application/protobuf")]
[RequestSizeLimit(64 * 1024)]
public sealed class PeopleController(PeopleService people) : ControllerBase
{
    [HttpPost]
    public Task<IActionResult> Create()
    {
        return Call(Person.Parser, people.Create);
    }

    [HttpPost]
    public Task<IActionResult> Get()
    {
        return Call(PersonId.Parser, people.Get);
    }

    [HttpPost]
    public Task<IActionResult> List()
    {
        return Call(EmptyMessage.Parser, people.List);
    }

    [HttpPost]
    public Task<IActionResult> Update()
    {
        return Call(Person.Parser, people.Update);
    }

    [HttpPost]
    public Task<IActionResult> Delete()
    {
        return Call(PersonId.Parser, people.Delete);
    }

    private async Task<IActionResult> Call<T>(MessageParser<T> parser, Func<T, IMessage> operation)
        where T : IMessage<T>
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, HttpContext.RequestAborted);
        HttpContext.RequestAborted.ThrowIfCancellationRequested();

        try
        {
            var request = parser.ParseFrom(body.ToArray());
            var response = operation(request);
            return File(response.ToByteArray(), "application/protobuf");
        }
        catch (InvalidProtocolBufferException)
        {
            return Failure(400, RpcCode.InvalidArgument, "Invalid Protobuf message.");
        }
        catch (RpcException ex)
        {
            switch (ex.StatusCode)
            {
                case RpcCode.InvalidArgument:
                    return Failure(400, ex.StatusCode, ex.Status.Detail);
                case RpcCode.NotFound:
                    return Failure(404, ex.StatusCode, ex.Status.Detail);
                default:
                    return Failure(500, ex.StatusCode, ex.Status.Detail);
            }
        }
    }

    private IActionResult Failure(int status, RpcCode code, string message)
    {
        Response.StatusCode = status;
        var error = new RpcError { Code = code.ToString(), Message = message };
        return File(error.ToByteArray(), "application/protobuf");
    }
}
