# project-file-close

Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.filecloseex

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.application.filecloseex

Retrieved (UTC): 2026-12-12T01:15:49.523292+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Application.FileCloseEx method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.application.filecloseex
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 234b657c-4138-ee55-d70e-44066e0e5b52
---

# Application.FileCloseEx method (Project)

Closes the active project.

## Syntax

*expression*. `FileCloseEx`( `_Save_`, `_NoAuto_`, `_CheckIn_` )

*expression* A variable that represents an **[Application](project.application)** object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *Save* | Optional | **Long** | Can be one of the following **PjSave** constants: **pjDoNotSave**, **pjSave**, or **pjPromptSave**. The default value is **pjPromptSave** for new project files and projects that have changed since the last save. |
| *NoAuto* | Optional | **Boolean** | **True** if an **Auto\_Close** macro is not run and the **Close** event is not raised. The default value is **False**. |
| *CheckIn* | Optional | **Variant** | **True** if file is checked in after closing. The default value is **False**. |

## Return value

**Boolean**

## Remarks

The CheckIn parameter can accept the value **True**, **False**, 0, 1, "Yes", or "No".

## Example

The following example saves and closes the active project.

```vb
Sub SaveAndCloseActiveProject()
 FileCloseEx pjSave
End Sub
```

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
