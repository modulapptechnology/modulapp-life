using Life.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Tests.Support;

public class TestFailureController : ApiControllerBase
{
    [HttpGet]
    public ActionResult<SampleResponse> Fail()
    {
        throw new InvalidOperationException("secret internal detail");
    }
}
