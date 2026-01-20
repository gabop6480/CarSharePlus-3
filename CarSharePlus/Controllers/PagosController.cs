using CarSharePlus.Data;
using CarSharePlusShared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarSharePlus.Controllers
{
    [Authorize]
    public class PagosController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PagosController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =====================================================
        // INDEX → ADMIN
        // =====================================================
        public async Task<IActionResult> Index()
        {
            var pagos = await _context.Pagos
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Usuario)
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Vehiculo)
                .Take(100)
                .ToListAsync();

            return View(pagos);
        }

        // =====================================================
        // CREATE GET
        // =====================================================
        // =====================================================
        // CREATE GET → Preparar formulario con reserva
        // =====================================================
        public async Task<IActionResult> Create(int reservaId)
        {
            // Traer la reserva completa con usuario y vehículo
            var reserva = await _context.Reservas
                .Include(r => r.Usuario)
                .Include(r => r.Vehiculo)
                .FirstOrDefaultAsync(r => r.Id == reservaId);

            if (reserva == null)
                return NotFound();

            var pago = new Pago
            {
                ReservaId = reserva.Id,
                FechaPago = DateTime.Now,
                Confirmado = false,
                Reserva = reserva // ❗ Importante para que la vista pueda mostrar los datos
            };

            return View(pago);
        }


        // =====================================================
        // 🔥 CREATE POST → CEREBRO DEL SISTEMA
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "User")]
        public async Task<IActionResult> Create(Pago pago)
        {
            var correo = User.Identity?.Name;

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Correo == correo);

            var reserva = await _context.Reservas
                .Include(r => r.Vehiculo)
                .FirstOrDefaultAsync(r => r.Id == pago.ReservaId);

            if (reserva == null)
                return NotFound();

            // 🔐 SOLO QUIEN RESERVÓ PUEDE PAGAR
            if (reserva.UsuarioId != usuario.Id)
                return Forbid();

            // 🚫 EVITAR DOBLE PAGO
            var existePagoConfirmado = await _context.Pagos
                .AnyAsync(p => p.ReservaId == pago.ReservaId && p.Confirmado);

            if (existePagoConfirmado)
            {
                ModelState.AddModelError("", "Ya existe un pago confirmado para esta reserva.");
                return View(pago);
            }

            // 💰 CÁLCULO REAL DEL MONTO
            var horas = (reserva.FechaFin - reserva.FechaInicio).TotalHours;

            if (horas <= 0)
            {
                ModelState.AddModelError("", "Las fechas de la reserva son inválidas.");
                return View(pago);
            }

            pago.Monto = Math.Round(
                (decimal)horas * reserva.Vehiculo.TarifaPorHora, 2
            );

            pago.FechaPago = DateTime.Now;

            // 👉 Aquí decides flujo:
            // true = pago inmediato
            // false = requiere confirmación del dueño
            pago.Confirmado = true;

            _context.Pagos.Add(pago);

            // ==============================
            // 🔁 ACTUALIZAR RESERVA
            // ==============================
            reserva.MontoPago = pago.Monto;
            reserva.Estado = EstadoReserva.Activa;

            // 🔐 OCUPAR VEHÍCULO
            reserva.Vehiculo.Disponible = false;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                $"Pago realizado. Reserva activada por ${pago.Monto}";

            return RedirectToAction("MisReservas", "Reservas");
        }

        // =====================================================
        // CONFIRMAR → SOLO DUEÑO DEL VEHÍCULO
        // =====================================================
        [Authorize(Roles = "User")]
        public async Task<IActionResult> Confirmar(int id)
        {
            var correo = User.Identity?.Name;

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Correo == correo);

            var pago = await _context.Pagos
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Vehiculo)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pago == null)
                return NotFound();

            // 🔐 SOLO DUEÑO DEL VEHÍCULO CONFIRMA
            if (pago.Reserva.Vehiculo.UsuarioId != usuario.Id)
                return Forbid();

            if (pago.Confirmado)
            {
                TempData["ErrorMessage"] = "El pago ya estaba confirmado.";
                return RedirectToAction(nameof(MisPagos));
            }

            pago.Confirmado = true;

            // 👉 Al confirmar activamos reserva
            pago.Reserva.Estado = EstadoReserva.Activa;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Pago confirmado correctamente.";
            return RedirectToAction(nameof(MisPagos));
        }

        // =====================================================
        // MIS PAGOS → COMO PAGADOR Y COMO DUEÑO
        // =====================================================
        [Authorize(Roles = "User")]
        public async Task<IActionResult> MisPagos()
        {
            var correo = User.Identity?.Name;

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Correo == correo);

            if (usuario == null)
                return RedirectToAction("Index", "Home");

            var pagos = await _context.Pagos
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Vehiculo)
                .Where(p =>
                    // YO PAGUÉ
                    p.Reserva.UsuarioId == usuario.Id

                    ||

                    // A MÍ ME DEBEN (soy dueño)
                    p.Reserva.Vehiculo.UsuarioId == usuario.Id
                )
                .AsNoTracking()
                .ToListAsync();

            ViewBag.UsuarioActual = usuario.Id;

            return View(pagos);
        }

        // =====================================================
        // DELETE → NO SI ESTÁ CONFIRMADO
        // =====================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var pago = await _context.Pagos
                .Include(p => p.Reserva)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pago == null)
                return RedirectToAction(nameof(Index));

            if (pago.Confirmado)
            {
                TempData["ErrorMessage"] =
                    "No se puede eliminar un pago confirmado.";
                return RedirectToAction(nameof(Index));
            }

            _context.Pagos.Remove(pago);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Pago eliminado correctamente.";

            return RedirectToAction(nameof(Index));
        }


        // GET: Pagos/Details/5
        [Authorize(Roles = "User")]
        public async Task<IActionResult> Details(int id)
        {
            var pago = await _context.Pagos
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Usuario)          // arrendatario
                .Include(p => p.Reserva)
                    .ThenInclude(r => r.Vehiculo)        // vehículo
                        .ThenInclude(v => v.Usuario)     // dueño del vehículo
                .FirstOrDefaultAsync(p => p.Id == id);


            if (pago == null)
                return NotFound();

            var correo = User.Identity?.Name;

            // 🔐 Validar que solo vea el dueño del vehículo o el que pagó
            if (pago.Reserva?.Usuario?.Correo != correo &&
            pago.Reserva?.Vehiculo?.Usuario?.Correo != correo)
            {
                return Forbid();
            }


            return View(pago);
        }

    }
}
