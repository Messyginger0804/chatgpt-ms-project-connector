# project-task-type

Source: https://learn.microsoft.com/en-us/office/vba/api/project.task.type

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.task.type

Retrieved (UTC): 2026-12-12T01:15:49.411128+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Task.Type property (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.task.type
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 27dcd65b-a655-0bff-2e40-4992816fb7a4
---

# Task.Type property (Project)

Gets or sets the way the task is calculated; that is, which one of units, duration, or work are fixed. Read/write **PjTaskFixedType**.

## Syntax

*expression*.**Type**

*expression* A variable that represents a [Task](project.task) object.

## Remarks

The **Type** property for a task can be one of the following **[PjTaskFixedType](project.pjtaskfixedtype)** constants: **pjFixedUnits**, **pjFixedDuration**, or **pjFixedWork**. The default value is **pjFixedUnits** for both automatically scheduled and manually scheduled tasks. The default task type can be set with the **DefaultTaskType** property for the **Project** object, or on the **Schedule** tab in the **Project Options** dialog box.

Note

Although the task type can be set for automatically scheduled tasks in the **Task Information** dialog box, the **Task type** drop-down list is disabled for manually scheduled tasks. However, you can programmatically change the task type for manually scheduled tasks. The **Task.Type** property is read/write for both manually scheduled and automatically scheduled tasks.

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
