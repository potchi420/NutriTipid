using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// The current food board for any signed-in page, in the localStorage shapes board.js reads (priceboard, dishes,
/// dishmeta, allergens). The session bridge writes the same object into the page on every load; this endpoint lets a
/// page refresh it without a reload.
/// </summary>
[Authorize]
public class FoodsController : Controller
{
    private readonly FoodBoardService _board;

    public FoodsController(FoodBoardService board)
    {
        _board = board;
    }

    [HttpGet("api/foods")]
    public async Task<IActionResult> Get()
    {
        Response.Headers.CacheControl = "no-store";
        return Json(await _board.GetClientBoardAsync());
    }
}
