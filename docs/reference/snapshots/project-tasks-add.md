# project-tasks-add

Source: https://learn.microsoft.com/en-us/office/vba/api/project.tasks.add

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.tasks.add

Retrieved (UTC): 2026-12-12T01:15:49.323895+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Tasks.Add method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.tasks.add
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 17ae285f-14d0-a7c2-95d7-16bf436791d0
---

# Tasks.Add method (Project)

Adds a **Task** object to a **Tasks** collection.

## Syntax

*expression*.**Add** (*Name*, *Before*)

*expression* A variable that represents a 'Tasks' object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *Name* | Optional | **String** | The name of the new task. The default value is an empty string (""). |
| *Before* | Optional | **Long** | The position of the task in its containing collection. The default value is the position of the last item in the collection. |

## Return value

**Task**
