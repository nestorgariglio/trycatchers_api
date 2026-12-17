using System;
using System.Collections.Generic;
using System.Text;

namespace TryCatchers.Domain.Appointments;

public sealed class  AppointmentSnapshots
{
    public sealed record AppointmentServiceSnapshot(

        string Id,
        string Name,
        int DurationMinutes,
        decimal Price           
        
        );
    public sealed record AppointmentProfesionalSnapshot(
        
            string Id,
            string Name
        );

    public sealed record AppointmentClientSnapshot(
        
            string Id,
            string Name,
            string Phone

        );

}
