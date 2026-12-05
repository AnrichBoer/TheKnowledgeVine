import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, ElementRef, inject, signal, untracked, viewChild, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { PortalAuth, portalError } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { ParentMessagesWindow, PortalParentMessagesApi, SendParentMessage } from './portal-parent-messages-api';

@Component({selector:'app-parent-message-compose',imports:[DatePipe,ReactiveFormsModule],templateUrl:'./portal-parent-message-compose.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-parent-messages.scss'})
export class PortalParentMessageCompose {
  readonly data=inject<{id:string;name:string}>(MAT_DIALOG_DATA);
  private readonly dialog=inject(MatDialogRef<PortalParentMessageCompose>);
  private readonly api=inject(PortalParentMessagesApi);private readonly auth=inject(PortalAuth);
  readonly connection=inject(PortalConnection);private readonly destroy=inject(DestroyRef);
  private readonly owner=this.auth.session()?.id;private disposed=false;
  readonly field=viewChild<ElementRef<HTMLTextAreaElement>>('messageField');
  readonly message=new FormControl('',{nonNullable:true,validators:[Validators.required,Validators.maxLength(500),Validators.pattern(/\S/)]});
  readonly context=signal<ParentMessagesWindow|null>(null);readonly busy=signal(false);readonly error=signal('');
  readonly uncertain=signal(false);readonly discarding=signal(false);readonly loading=signal(false);
  private pending:SendParentMessage|null=null;
  constructor() {
    inject(PortalReloadSafety).protect(()=>this.busy() || this.message.dirty,this.destroy,this.message.valueChanges);
    effect(()=>{const id=this.auth.session()?.id;if(id!==this.owner)untracked(()=>{this.message.reset();this.dialog.close();});});
    const unload=(event:BeforeUnloadEvent)=>{if(this.message.dirty || this.busy()){event.preventDefault();event.returnValue='';}};
    window.addEventListener('beforeunload',unload);this.destroy.onDestroy(()=>{this.disposed=true;window.removeEventListener('beforeunload',unload);this.message.reset();this.pending=null;});
    this.dialog.keydownEvents?.().pipe(takeUntilDestroyed(this.destroy)).subscribe(event=>{if(event.key==='Escape'){event.preventDefault();this.cancel();}});
    this.dialog.backdropClick?.().pipe(takeUntilDestroyed(this.destroy)).subscribe(()=>this.cancel());
    void this.refreshDate();
  }
  private current(){return !this.disposed && this.auth.session()?.id===this.owner;}
  async refreshDate(){if(this.loading())return;this.loading.set(true);try{const data=await this.api.list('parent',this.data.id);if(this.current())this.context.set(data);}catch(e){if(this.current()){this.context.set(null);this.error.set(portalError(e));}}finally{if(this.current())this.loading.set(false);}}
  async send(){
    if(this.busy() || this.message.invalid || !this.context() || !this.connection.online())return;
    const bytes=new Uint8Array(16);crypto.getRandomValues(bytes);bytes[6]=(bytes[6]&15)|64;bytes[8]=(bytes[8]&63)|128;
    const hex=Array.from(bytes,b=>b.toString(16).padStart(2,'0')).join('');
    this.pending??={requestId:`${hex.slice(0,8)}-${hex.slice(8,12)}-${hex.slice(12,16)}-${hex.slice(16,20)}-${hex.slice(20)}`,message:this.message.value,expectedTargetDate:this.context()!.targetDate};
    this.busy.set(true);this.error.set('');
    try{await this.api.send(this.data.id,this.pending);if(this.current()){this.message.markAsPristine();this.dialog.close(true);}}
    catch(e){if(this.current()){
      this.error.set(portalError(e));
      if(e instanceof HttpErrorResponse && [0,502,503,504].includes(e.status)){this.uncertain.set(true);this.error.set('We could not confirm delivery. Retry this same note to check safely; it will not be sent twice.');}
      else{this.uncertain.set(false);this.pending=null;if(e instanceof HttpErrorResponse && e.status===409)await this.refreshDate();}
    }}finally{if(this.current())this.busy.set(false);}
  }
  cancel(){if(this.busy())return;if(this.message.dirty){this.discarding.set(true);return;}this.dialog.close();}
  discard(){this.message.markAsPristine();this.dialog.close();}
  mayLeave(){if(this.busy())return false;if(this.message.dirty && !window.confirm('Leave this parent note? Your unsent text will be discarded.'))return false;this.discard();return true;}
}
