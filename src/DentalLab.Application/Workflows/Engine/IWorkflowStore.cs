// Persistence seam for the workflow engine. Guards, transitions and audit live in
// WorkflowEngineService; this port only performs tenant-pinned reads/writes.

using DentalLab.Domain.Workflows;

namespace DentalLab.Application.Workflows.Engine;
