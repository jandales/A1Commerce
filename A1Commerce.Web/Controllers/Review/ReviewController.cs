using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class ReviewController : BaseController<Review>
    {
        private readonly IReviewBusinessLayer _reviews;

        public ReviewController(IReviewBusinessLayer service) : base(service)
        {
            _reviews = service;
        }

        [HttpPut("{id:int}/block")]
        public async Task<IActionResult> Block(int id)
        {
            return OkResponse(await _reviews.ToggleBlockAsync(id));
        }

        [HttpPost("delete-many")]
        public async Task<IActionResult> DeleteMany([FromBody] List<int> ids)
        {
            await _reviews.DeleteManyAsync(ids);
            return OkResponse(ids.Count);
        }
    }
}
