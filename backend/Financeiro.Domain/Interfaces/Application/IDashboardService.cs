using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;

namespace Financeiro.Domain.Interfaces.Application;

public interface IDashboardService
{
    DashboardResumoDTO MontarResumo(AuthData auth);
}
