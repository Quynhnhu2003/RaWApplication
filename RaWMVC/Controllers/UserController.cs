using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.ViewModels;
using Microsoft.EntityFrameworkCore;
using RaWMVC.ViewComponents;
using RaWMVC.Data.Entities;

namespace RaWMVC.Controllers
{
    [Authorize(Roles = "Admintrator")]
    [AutoValidateAntiforgeryToken]
    public class UserController : Controller
    {
        private readonly RaWDbContext _context;
        private readonly SignInManager<RaWMVCUser> _signInManager;
        private readonly UserManager<RaWMVCUser> _userManager;
        private readonly RoleManager<RaWMVCRole> _roleManager;
        private readonly ILogger<UserController> _logger;

        public UserController(RaWDbContext context, UserManager<RaWMVCUser> userManager,
            SignInManager<RaWMVCUser> signInManager, RoleManager<RaWMVCRole> roleManager,
            ILogger<UserController> logger)
        {
            _context = context;
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int page=1)
        {
            var q=_userManager.Users.AsNoTracking(); search=search?.Trim(); if(search?.Length>100)return BadRequest();
            if(!string.IsNullOrEmpty(search)) q=q.Where(u=>u.UserName!.Contains(search)||u.Email!.Contains(search));
            var total=await q.CountAsync(); page=Math.Clamp(page,1,Math.Max(1,(total+19)/20));
            var rows=await q.OrderBy(u=>u.UserName).ThenBy(u=>u.Id).Skip((page-1)*20).Take(20).ToListAsync();
            var roles=new Dictionary<string,string>(); foreach(var u in rows) roles[u.Id]=string.Join(", ",await _userManager.GetRolesAsync(u));
            ViewBag.UserRoles=roles; ViewBag.Page=page; ViewBag.TotalPages=Math.Max(1,(total+19)/20); ViewBag.Search=search;
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(AccountViewModel accountVM)
        {
            return StatusCode(409, "Account creation is disabled in the demo admin console. Use normal registration.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var user = await _userManager.Users.Where(r => r.Id == id).SingleOrDefaultAsync();
            if (user == null) return BadRequest();

            var currentRoles = await _userManager.GetRolesAsync(user);
            var currentRole = currentRoles.FirstOrDefault() ?? string.Empty;

            ViewBag.Roles = await _roleManager.Roles.ToListAsync();

            var model = new AccountViewModel
            {
                Id = user.Id,
                Username = user.UserName ?? string.Empty, // Change Email to Username
                Role = currentRole ?? string.Empty
            };

            return RedirectToAction(nameof(Index), new { search = user.UserName });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(AccountViewModel accountVM)
        {
            return StatusCode(409, "Account identity and role changes are disabled in the demo admin console.");
        }

        [HttpPost]
        public IActionResult Delete(string id) => Conflict(new { status = false, message = "Permanent account deletion is disabled in the demo console." });

        public IActionResult ReloadAccountList()
        {
            return ViewComponent(nameof(AccountList));
        }
    }
}
