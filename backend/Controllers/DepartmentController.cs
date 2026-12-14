using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;

using TalentSphereAPI.DTOs.Department;

using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers

{

    [Route("api/v1/organization/departments")]

    [ApiController]

    public class DepartmentController : ControllerBase

    {

        private readonly IDepartmentService _departmentService;

        public DepartmentController(IDepartmentService departmentService)

        {

            _departmentService = departmentService;

        }

        // CREATE

        [HttpPost]

        public async Task<IActionResult> AddDepartment(CreateDepartmentDto dto)

        {

            // The organization always comes from the caller's token, never the request body.
            var organizationId = Caller.OrganizationId(User);
            if (organizationId == null) return Forbid();
            dto.OrganizationId = organizationId.Value;

            var result = await _departmentService.AddDepartmentAsync(dto);

            if (result != "Department Created Successfully")

                return BadRequest(new { Message = result });

            return Ok(new { Message = result });

        }

        // GET ALL (you should pass organizationId via query or auth later)

        [HttpGet]

        public async Task<IActionResult> GetDepartments()

        {

            // Scoped to the caller's organization (any organizationId query value is ignored).
            var organizationId = Caller.OrganizationId(User);
            if (organizationId == null) return Forbid();

            var departments =

                await _departmentService.GetDepartmentsAsync(organizationId.Value);

            return Ok(departments);

        }

        // GET BY ID

        [HttpGet("{id}")]

        public async Task<IActionResult> GetDepartmentById(int id)

        {
            if (!await OwnsDepartmentAsync(id))
                return NotFound(new { Message = "Department Not Found" });


            var department = await _departmentService.GetDepartmentByIdAsync(id);

            if (department == null)

                return NotFound(new { Message = "Department Not Found" });

            return Ok(department);

        }

        // UPDATE

        [HttpPut("{id}")]

        public async Task<IActionResult> UpdateDepartment(int id, UpdateDepartmentDto dto)

        {
            if (!await OwnsDepartmentAsync(id))
                return NotFound(new { Message = "Department Not Found" });


            var result = await _departmentService.UpdateDepartmentAsync(id, dto);

            if (result != "Updated Successfully")

                return BadRequest(new { Message = result });

            return Ok(new { Message = result });

        }

        // DELETE

        [HttpDelete("{id}")]

        public async Task<IActionResult> DeleteDepartment(int id)

        {
            if (!await OwnsDepartmentAsync(id))
                return NotFound(new { Message = "Department Not Found" });


            var result = await _departmentService.DeleteDepartmentAsync(id);

            if (result != "Deleted Successfully")

                return BadRequest(new { Message = result });

            return Ok(new { Message = result });

        }

            /// <summary>True only for a department of the caller's own organization.</summary>
        private async Task<bool> OwnsDepartmentAsync(int departmentId)
        {
            var organizationId = Caller.OrganizationId(User);
            if (organizationId == null) return false;
            var own = await _departmentService.GetDepartmentsAsync(organizationId.Value);
            return own.Any(d => d.DepartmentId == departmentId);
        }
    }
}
