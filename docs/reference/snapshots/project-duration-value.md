# project-duration-value

Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.durationvalue

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.application.durationvalue

Retrieved (UTC): 2026-12-12T01:15:50.141482+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Application.DurationValue method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.application.durationvalue
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 95eb0f27-3013-d810-7a3f-dded975caaec
---

# Application.DurationValue method (Project)

Returns the number of minutes in a duration.

## Syntax

*expression*. `DurationValue`( `_Duration_` )

*expression* A variable that represents an **[Application](project.application)** object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *Duration* | Required | **String** | The duration to be expressed in minutes. |

## Return value

**Variant**

## Example

The following example adds the entered value to the duration of the selected task.

```vb
Sub DurationAdder()

 Dim Temp As String

 Temp = InputBox$("Enter amount by which to increase the duration:")
 ActiveCell.Task.Duration = ActiveCell.Task.Duration + DurationValue(Temp)

End Sub
```

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
