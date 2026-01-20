using CarSharePlus.Data;
using CarSharePlusShared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSharePlus.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UsuariosApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public UsuariosApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/usuarios/perfil
        [HttpGet("perfil")]
        public async Task<ActionResult<Usuario>> GetMiPerfil()
        {
            var correo = User.Identity?.Name;
            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Correo == correo);

            if (usuario == null) return NotFound();

            return usuario;
        }

        // PUT: api/usuarios/perfil
        [HttpPut("perfil")]
        public async Task<IActionResult> UpdatePerfil(Usuario usuario)
        {
            var correo = User.Identity?.Name;
            var usuarioDb = await _context.Usuarios.FirstOrDefaultAsync(u => u.Correo == correo);

            if (usuarioDb == null) return Unauthorized();
            if (usuarioDb.Id != usuario.Id) return BadRequest("No puedes modificar el ID.");

            // Actualizar solo datos permitidos
            usuarioDb.Nombre = usuario.Nombre;
            usuarioDb.Telefono = usuario.Telefono;
            // No permitimos cambiar rol o correo por seguridad básica en este endpoint

            try
            {
                await _context.SaveChangesAsync();
                return NoContent();
            }
            catch (DbUpdateConcurrencyException)
            {
                return StatusCode(500, "Error de concurrencia al actualizar.");
            }
        }
    }
}