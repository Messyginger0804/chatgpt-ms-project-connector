# project-task-dependencies-add

Source: https://learn.microsoft.com/en-us/office/vba/api/project.taskdependencies.add

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.taskdependencies.add

Retrieved (UTC): 2026-12-12T01:15:49.680063+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: TaskDependencies.Add method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.taskdependencies.add
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 7873dae3-f417-d4a6-f130-6b872e7fc02b
---

# TaskDependencies.Add method (Project)

Adds a **TaskDependency** object to a **TaskDependencies** collection.

## Syntax

*expression*.**Add** (*From*, *Type*, *Lag*)

*expression* A variable that represents a 'TaskDependencies' object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *From* | Required | **Object** | The **Task** object specified becomes a predecessor of the task specified by expression. |
| *Type* | Optional | **Long** | The type of relationship between the linked tasks. Can be one of the **[PjTaskLinkType](project.pjtasklinktype)** constants. The default value is **pjFinishToStart**. |
| *Lag* | Optional | **Variant** | The duration of lag time between linked tasks. To specify lead time between tasks, use a negative value. String values default to days unless otherwise specified. Non-string values are interpreted as minutes. The default value is 0. |

## Return value

**TaskDependency**
