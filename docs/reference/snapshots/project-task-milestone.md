# project-task-milestone

Source: https://learn.microsoft.com/en-us/office/vba/api/project.task.milestone

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.task.milestone

Retrieved (UTC): 2026-12-12T01:15:49.626804+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Task.Milestone property (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.task.milestone
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: e05c9f9a-d274-9574-fab0-ce816517d3f0
---

# Task.Milestone property (Project)

**True** if the task is a milestone. Read/write **Variant**.

## Syntax

*expression*. `Milestone`

*expression* A variable that represents a [Task](project.task) object.

## Example

The following example marks as milestones any tasks in the active project with names that begin with the word "Inspection."

```vb
Sub MarkInspectionTasks()

 Dim T As Task ' Task object used in For Each loop
 Dim MilestoneName As String
 Dim NameLength As Integer

 MilestoneName = "Inspection"
 NameLength = Len(MilestoneName)

 For Each T In ActiveProject.Tasks
 ' If the task's name begins with Inspection, it's a milestone.
 If UCase(Left(T.Name, NameLength)) = UCase(MilestoneName) Then
 T.Milestone = True
 End If
 Next T

End Sub
```

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
