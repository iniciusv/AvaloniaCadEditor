using AvaloniaCadEditor.Domain.Entities;
using AvaloniaCadEditor.Domain.ValueObjects;

namespace AvaloniaCadEditor.Application.Commands;

/// <summary>
/// Ferramenta cujo arraste pode sair do plano de trabalho, como o Mover travado na normal do plano (seta
/// para cima). O ponto que as ferramentas recebem é o cursor projetado no plano, que nunca sai dele; por
/// isso, enquanto <see cref="IsDraggingOffPlane"/>, a viewport entrega o raio do mouse, mesmo quando ele
/// não cruza o plano (olhando de lado, acima do horizonte).
/// Raio em coordenadas locais do plano de trabalho, como os pontos de <see cref="ICommandTool"/>.
/// </summary>
public interface IOffPlaneDragTool
{
    bool IsDraggingOffPlane { get; }

    /// <summary>O mouse moveu: chamado depois de <see cref="ICommandTool.OnMouseMove"/>, quando houve um.</summary>
    void OnMouseRay(Sketch sketch, Point3D rayPoint, Vector3D rayDirection);

    /// <summary>O clique que conclui o arraste, no lugar de <see cref="ICommandTool.OnMouseDown"/>.</summary>
    void OnMouseRayDown(Sketch sketch, Point3D rayPoint, Vector3D rayDirection);
}
