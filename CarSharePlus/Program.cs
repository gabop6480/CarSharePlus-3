using CarSharePlus.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------------
// 🛠️ PARCHE DE SEGURIDAD SSL (SOLUCIÓN 2)
// -----------------------------------------------------------------------------
// 1. Obtenemos la cadena de conexión base desde la configuración
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// 2. Verificamos si falta la instrucción de confianza y la agregamos forzosamente.
// Esto evita el error: "La cadena de certificación fue emitida por una entidad en la que no se confía"
if (!connectionString.Contains("TrustServerCertificate=True", StringComparison.OrdinalIgnoreCase))
{
    connectionString += ";TrustServerCertificate=True;";
}

// 3. Inicializamos el DbContext usando la cadena de conexión modificada/segura
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
// -----------------------------------------------------------------------------


// MVC
builder.Services.AddControllersWithViews();

// 🔐 Autenticación con cookies
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        // NOTA: Estas rutas deben coincidir con tus Controladores reales.
        // Si usas AccountController, asegúrate que las rutas sean /Account/...
        // Si usas UsuariosController, déjalas como /Usuarios/...
        // Según tu código anterior corregido, deberías usar las rutas correctas aquí.
        // Voy a dejar las que tenías en el archivo que subiste, pero revisa si debes cambiarlas a /Account/Login
        options.LoginPath = "/Usuarios/Login";
        options.AccessDeniedPath = "/Usuarios/AccessDenied";
        options.LogoutPath = "/Usuarios/Logout";

        options.ExpireTimeSpan = TimeSpan.FromMinutes(30); // duración de la sesión
        options.SlidingExpiration = true;                  // renueva la cookie si hay actividad
    });

// 🔒 Autorización por roles
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("UserOnly", policy => policy.RequireRole("User"));
});

var app = builder.Build();

// Middleware recomendado
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Activar autenticación y autorización
app.UseAuthentication();
app.UseAuthorization();

// Rutas MVC
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();