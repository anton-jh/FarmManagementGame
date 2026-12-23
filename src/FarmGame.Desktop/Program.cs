using FarmGame.Desktop;
using FarmGame.Desktop.Errors;

try
{
    using var game = new FarmGameApp();
    game.Run();
}
catch (Exception ex)
{
    ErrorLog.Write("Unhandled exception", ex);
    throw;
}
