# project-resource-material-label

Source: https://learn.microsoft.com/en-us/office/vba/api/project.resource.materiallabel

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.resource.materiallabel

Retrieved (UTC): 2026-12-12T01:15:49.817591+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Resource.MaterialLabel property (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.resource.materiallabel
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 3887c41f-e0f0-5404-4dc0-1be157dfc07d
---

# Resource.MaterialLabel property (Project)

Gets or sets the label for a material resource. Read/write **String**.

## Syntax

*expression*. `MaterialLabel`

*expression* A variable that represents a [Resource](project.resource) object.

## Remarks

The **MaterialLabel** property does not return any meaningful information for non-material resources, such as people or machines. Setting a value returns a trappable error (error code 1101) when applied to non-material resources.

## Example

This example goes through the list of resources in the current project and sets the material label for all material resources to "pallet." (The error trapping in this example is only to illustrate how you might handle an expected exception. In a real-life example, you would probably include a test such as the following:

```vb
If InStr(R.Name, "bricks") <> 0 Then...
```

The test would ensure that you only assign the material label to paving bricks, red bricks, and so on.

```vb
Sub FixLabels()
 Dim R As Resource

 On Error GoTo ErrTrap:

 For Each R In ActiveProject.Resources
 If R.MaterialLabel <> "pallet" Then R.MaterialLabel = "pallet"
 Next R

 Exit Sub

ErrTrap:
 If Err.Number = 1101 Then
 Err.Clear
 Resume Next
 Else
 MsgBox Err.Description, vbExclamation, "Error"
 End If
End Sub
```

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
