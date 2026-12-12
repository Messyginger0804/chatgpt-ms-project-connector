# project-assignments-add

Source: https://learn.microsoft.com/en-us/office/vba/api/project.assignments.add

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.assignments.add

Retrieved (UTC): 2026-12-12T01:15:49.961381+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Assignments.Add method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.assignments.add
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 67d7922d-6ecd-bd40-5a66-bab4a3396dad
---

# Assignments.Add method (Project)

Adds an **Assignment** object to an **Assignments** collection.

## Syntax

*expression*.**Add** (*TaskID*, *ResourceID*, *Units*)

*expression* A variable that represents an 'Assignments' object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *TaskID* | Optional | **Long** | The identification number of a task. Required if the parent object is a resource. The task is assigned the resource specified by ResourceID. The default value of **TaskID** is the identification number of the parent object of the **Assignments** collection if the parent object is a **Task** object. |
| *ResourceID* | Optional | **Long** | The identification number of a resource. Required if the parent object is a task. The resource is assigned the task specified with the TaskID argument. The default value of ResourceID is the identification number of the parent object of the **Assignments** collection if the parent object is a **Resource** object. |
| *Units* | Optional | **Variant** | The number of resource units, expressed as a decimal or percentage, to assign to the task. The default value is 1 or 100%, depending on whether the **Show assignment units as a** setting is **Decimal** or **Percentage**, on the **Schedule** tab of the **Project Options** dialog box. If the maximum number of units is less than 1 (or the maximum percentage is less than 100%), the default value of the Units argument is the maximum number of units (or the maximum percentage). |

## Return value

**Assignment**
