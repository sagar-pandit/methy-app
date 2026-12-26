import { httpResource } from '@angular/common/http';
import { Component } from '@angular/core';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { Account } from './account.models';

@Component({
  selector: 'app-profile-page',
  imports: [RequestStatus],
  templateUrl: './profile.page.html',
  styleUrl: './profile.page.scss',
})
export class ProfilePage {
  protected readonly account = httpResource<Account>(() => '/api/v1/me');
  protected readonly retryIn = retryOnce(this.account);
}
