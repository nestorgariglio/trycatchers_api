namespace TryCatchers.Domain.Appointments;

public enum AppointmentStatus
{
    Pending,
    Completed,
    Cancelled
}

public enum AppointmentSource
{
    Web,
    Staff
}

public enum PaymentMethod
{
    Efectivo,
    Transferencia,
    TarjetaDebito,
    TarjetaCredito,
    MercadoPago
}
