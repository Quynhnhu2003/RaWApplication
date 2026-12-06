using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data.Entities;
using RaWMVC.ViewComponents;
using RaWMVC.ViewModels;

namespace RaWMVC.Controllers
{
    [Authorize(Roles = "Admintrator")]
    [AutoValidateAntiforgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class RoleController : Controller
    {
        private readonly RoleManager<RaWMVCRole> _roleManager;

        public RoleController(RoleManager<RaWMVCRole> roleManager)
        {
            _roleManager = roleManager;
        }
        [HttpGet]
        public IActionResult Index() => View();

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return BadRequest();
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null) return NotFound();
            return View(nameof(Index), new RoleViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty,
                Description = role.Description
            });
        }

        // Demo administration is read-only for identity roles.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(RoleViewModel roleVM) => ReadOnly();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(RoleViewModel roleVM) => ReadOnly();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string id) => ReadOnly();

        [HttpGet]
        public IActionResult ReloadRoleList() => ViewComponent(nameof(RoleList));

        private IActionResult ReadOnly() => Conflict(new
        {
            status = false,
            success = false,
            message = "Role management is read-only in this demo."
        });
    }
}
