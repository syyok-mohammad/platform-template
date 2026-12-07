import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TextareaModule } from 'primeng/textarea';
import { environment } from '../../../environments/environment';
import { AuthStore } from '../../core/auth/auth.store';
import { FeaturesService } from '../../core/features/features.service';

interface Turn {
  role: 'user' | 'assistant';
  content: string;
}

/**
 * Chat with the local model through the backend's LLM gateway (never directly: the browser has no model URL or key).
 * Streams the answer over server-sent events from POST /assistant/chat/stream.
 */
@Component({
  selector: 'app-assistant',
  imports: [FormsModule, TranslatePipe, ButtonModule, TextareaModule, MessageModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-header">
      <div>
        <h1>{{ 'assistant.title' | translate }}</h1>
        <p class="muted">{{ 'assistant.subtitle' | translate: { provider: provider() } }}</p>
      </div>
      <p-button icon="pi pi-trash" [label]="'assistant.clear' | translate" [text]="true" severity="secondary" (onClick)="turns.set([])" />
    </div>
    @if (!features.enabled('ai')) {
      <p-message severity="warn" [text]="'assistant.disabled' | translate" />
    } @else {
      <div class="chat app-card">
        <div class="chat-log">
          @for (t of turns(); track $index) {
            <div class="bubble" [class.mine]="t.role === 'user'"><span dir="auto" class="prewrap">{{ t.content }}</span></div>
          } @empty {
            <p class="muted center">{{ 'assistant.empty' | translate }}</p>
          }
          @if (error()) { <p-message severity="error" [text]="error()! | translate" /> }
        </div>
        <form class="chat-input" (ngSubmit)="send()">
          <textarea pTextarea name="message" [(ngModel)]="message" rows="2" [autoResize]="true" dir="auto"
                    [placeholder]="'assistant.placeholder' | translate" (keydown.enter)="onEnter($any($event))"></textarea>
          <p-button type="submit" icon="pi pi-send" styleClass="flip-rtl" [loading]="busy()" [disabled]="!message.trim()" [ariaLabel]="'assistant.send' | translate" />
        </form>
      </div>
      <p class="muted small mt-2">{{ 'assistant.notice' | translate }}</p>
    }
  `
})
export class AssistantPage {
  private readonly auth = inject(AuthStore);
  protected readonly features = inject(FeaturesService);
  protected readonly turns = signal<Turn[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected message = '';

  protected provider(): string {
    return String(this.features.setting<string>('ai', 'provider') ?? '');
  }

  /** Enter sends, Shift+Enter adds a line. */
  protected onEnter(event: KeyboardEvent): void {
    if (event.shiftKey) return;
    event.preventDefault();
    void this.send();
  }

  protected async send(): Promise<void> {
    const text = this.message.trim();
    if (!text || this.busy()) return;
    const history = this.turns();
    this.turns.set([...history, { role: 'user', content: text }, { role: 'assistant', content: '' }]);
    this.message = '';
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.stream(text, history);
    } catch {
      this.error.set('ai.unavailable');
    } finally {
      this.busy.set(false);
    }
  }

  /** fetch + ReadableStream instead of EventSource, because EventSource cannot POST or send the bearer token. */
  private async stream(message: string, history: Turn[]): Promise<void> {
    const post = () => fetch(`${environment.apiBase}/assistant/chat/stream`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${this.auth.accessToken()}` },
      body: JSON.stringify({ message, history })
    });
    let response = await post();
    if (response.status === 401 && (await this.auth.refresh())) response = await post();
    if (!response.ok || !response.body) throw new Error(String(response.status));

    const reader = response.body.getReader();
    const decoder = new TextDecoder();
    let buffer = '';
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      buffer += decoder.decode(value, { stream: true });
      const events = buffer.split('\n\n');
      buffer = events.pop() ?? '';
      for (const event of events) {
        if (event.startsWith('event: error')) throw new Error('ai.unavailable');
        const data = event.split('\n').find(l => l.startsWith('data: '));
        if (!data || event.startsWith('event: done')) continue;
        const chunk = JSON.parse(data.slice(6)) as string;
        this.turns.update(t => [...t.slice(0, -1), { role: 'assistant', content: t[t.length - 1].content + chunk }]);
      }
    }
  }
}
