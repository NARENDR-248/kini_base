using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.DTOs.Payment;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Route("api/v1")]
    public class PaymentController : ControllerBase
    {
        private readonly IPaymentService _service;

        public PaymentController(IPaymentService service)
        {
            _service = service;
        }
        // Legacy card-gateway checkout (Phase 4 security fix).
        // The live student flow is the UPI enrollment, which uses its own expiring
        // enrollment access key and is not affected. This endpoint now needs a
        // signed-in student, and the order always belongs to the user in the token:
        // a userId sent by the browser is never trusted.
        [HttpPost("orders/create")]
        public async Task<IActionResult> CreateOrder(CreateOrderDto dto)
        {
            if (Caller.UserId(User) is not int userId)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Sign in with a student account to place an order." });

            if (dto.UserId != 0 && dto.UserId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only place orders for your own account." });

            dto.UserId = userId;
            var result = await _service.CreateOrderAsync(dto);
            return Ok(result);
        }

        // No payment gateway is integrated on the server, so a gateway callback can't
        // be verified here. Until one is, nothing is ever marked as paid through this
        // endpoint (it previously recorded "Success" for any order id without proof).
        [HttpPost("payments/verify")]
        public async Task<IActionResult> VerifyPayment(VerifyPaymentDto dto)
        {
            var order = await _service.GetOrderAsync(dto.OrderId);
            if (order == null || (!Caller.IsSuperAdmin(User) && order.UserId != Caller.UserId(User)))
                return NotFound(new { message = "Order not found." });

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Online card payments are not configured. Please pay by UPI from the course enrollment page."
            });
        }

        [AllowAnonymous] // guest checkout
        [HttpPost("coupons/validate")]
        public async Task<IActionResult> ValidateCoupon(CouponDto dto)
        {
            var result = await _service.ValidateCouponAsync(dto);
            return Ok(result);
        }

        // Orders and payment history belong to the signed-in user: the user id always
        // comes from the token, never from the request (Phase 3 tenant review).
        // Super Admin can read any order.
        [HttpGet("orders/{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            var order = await _service.GetOrderAsync(id);

            if (order == null)
                return NotFound();

            if (!Caller.IsSuperAdmin(User) && order.UserId != Caller.UserId(User))
                return NotFound();

            return Ok(order);
        }

        [HttpGet("payments/history")]
        public async Task<IActionResult> PaymentHistory()
        {
            if (Caller.UserId(User) is not int userId)
                return Ok(Array.Empty<object>());

            var history = await _service.GetPaymentHistoryAsync(userId);
            return Ok(history);
        }
    }
}
