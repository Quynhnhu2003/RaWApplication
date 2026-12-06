using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace RaWMVC.ViewModels
{
	[Bind("Id, Email, Username, Password, ConfirmPassword, Role, ProfilePicture")]
	public class AccountViewModel
	{
        public string Id { get; set; } = string.Empty;
        [Required]
		[EmailAddress]
		public string Email { get; set; } = string.Empty;
		public string Username { get; set; } = string.Empty;

        [Required]
		[DataType(DataType.Password)]
		public string Password { get; set; } = string.Empty;

		[Required]
		[DataType(DataType.Password)]
		[Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
		public string ConfirmPassword { get; set; } = string.Empty;
		public string? ProfilePicture{ get; set; }

		public string Role { get; set; } = string.Empty;
		public IList<string> Roles { get; set; } = new List<string>();
	}
}
