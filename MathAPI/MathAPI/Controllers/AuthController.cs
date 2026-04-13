using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Firebase.Auth;
using MathAPI.Models;
using MathAPI.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;

namespace MathAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : Controller
    {
        private readonly IConfiguration configuration;
        private readonly FirebaseAuthProvider auth;
        private byte[] key;

        public AuthController(IConfiguration configuration)
        {
            configuration = configuration;
            var firebaseApiKey = configuration["FirebaseMathApp"];
            var jwtKey = configuration["MathAppJwtKey"];
            
            auth = new FirebaseAuthProvider(new FirebaseConfig(firebaseApiKey));
            key = Encoding.ASCII.GetBytes(jwtKey);
        }

        [HttpPost("Register")]
        public async Task<IActionResult> Register(Login login)
        {
            try
            {
                await auth.CreateUserWithEmailAndPasswordAsync(login.Email, login.Password);

                var fbAuthLink = await auth.SignInWithEmailAndPasswordAsync(login.Email, login.Password);
                string currentUserId = fbAuthLink.User.LocalId;
                string currentUserEmail = fbAuthLink.User.Email;

                if (currentUserId != null)
                {
                    var tokenHandler = new JwtSecurityTokenHandler();
                    
                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.NameIdentifier, currentUserId),
                        new Claim(ClaimTypes.Email, currentUserEmail),
                        new Claim("UserId", currentUserId)
                    };

                    var tokenDescriptor = new SecurityTokenDescriptor
                    {
                        Subject = new ClaimsIdentity(claims),
                        Expires = DateTime.UtcNow.AddDays(1),
                        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
                    };

                    var token = tokenHandler.CreateToken(tokenDescriptor);
                    var tokenString = tokenHandler.WriteToken(token);

                    return Ok(new AuthResponse(tokenString,currentUserId));
                }
                return BadRequest("Registration failed.");
            }
            catch (FirebaseAuthException ex)
            {
                var firebaseEx = JsonConvert.DeserializeObject<FirebaseErrorModel>(ex.ResponseData);
                return Unauthorized(firebaseEx?.error?.message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost("Login")]
        public async Task<IActionResult> Login(Login login)
        {
            try
            {
                var fbAuthLink = await auth.SignInWithEmailAndPasswordAsync(login.Email, login.Password);
                string currentUserId = fbAuthLink.User.LocalId;
                string currentUserEmail = fbAuthLink.User.Email;

                if (currentUserId != null)
                {
                    var tokenHandler = new JwtSecurityTokenHandler();

                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.NameIdentifier, currentUserId),
                        new Claim(ClaimTypes.Email, currentUserEmail),
                        new Claim("UserId", currentUserId)
                    };

                    var tokenDescriptor = new SecurityTokenDescriptor
                    {
                        Subject = new ClaimsIdentity(claims),
                        Expires = DateTime.UtcNow.AddDays(1),
                        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
                    };

                    var token = tokenHandler.CreateToken(tokenDescriptor);
                    var tokenString = tokenHandler.WriteToken(token);

                    return Ok(new AuthResponse(tokenString,currentUserId));
                }
                return Unauthorized("Login failed.");
            }
            catch (FirebaseAuthException ex)
            {
                var firebaseEx = JsonConvert.DeserializeObject<FirebaseErrorModel>(ex.ResponseData);

                AuthLogger.Instance.LogError(
                    $"{firebaseEx?.error?.message} - User: {login.Email} - IP: {HttpContext.Connection.RemoteIpAddress} - Browser: {Request.Headers.UserAgent}"
                );

                return Unauthorized(firebaseEx?.error?.message);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost("Logout")]
        public IActionResult Logout()
        {
            return Ok(new { message = "Logged out successfully" });
        }
    }
}