import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';

/** Asks before a basket from another restaurant is emptied. Closes with true to replace it. */
@Component({
  selector: 'app-replace-basket-dialog',
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>Replace your basket?</h2>
    <mat-dialog-content>
      <p>
        Your basket holds items from {{ restaurant }}. A basket can hold one restaurant's items
        only.
      </p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="false">Keep basket</button>
      <button mat-flat-button type="button" [mat-dialog-close]="true">Replace</button>
    </mat-dialog-actions>
  `,
})
export class ReplaceBasketDialog {
  protected readonly restaurant = inject<string | null>(MAT_DIALOG_DATA) ?? 'another restaurant';
}
