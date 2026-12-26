using System;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Steer addresses one existing turn. No model, effort or start parameters
        // are inherited from the controls for the next turn.
        private static Map SteerInput(Chat t,string text)
        {
            if(t==null||String.IsNullOrWhiteSpace(t.Id)||t.New||String.IsNullOrWhiteSpace(t.Turn))
                throw new InvalidOperationException("Missing active turn");
            return new Map{
                {"threadId",t.Id},{"expectedTurnId",t.Turn},
                {"input",WithMentions(t,text).Get("input")}
            };
        }

        private async void Steer(Chat t)
        {
            if(t==null||t!=active||t.Steering||shutting||preview)return;
            Chat owner;
            if(!connected||pipe==null||!loggedIn||!t.Attached||!t.Live||t.Sending||t.Reading||
                t.External||t.Unknown||String.IsNullOrWhiteSpace(t.Id)||t.New||String.IsNullOrWhiteSpace(t.Turn)||
                !catalog.TryGetValue(t.Id,out owner)||owner!=t){
                Message(L.T("本工位当前没有可补充的任务。草稿已保留。","No active task to steer. Your draft is safe."));return;
            }
            if(Pasting(t)){Message(L.T("正在添加附件，请稍后补充。","Wait for the attachments to finish loading."));return;}
            string draft=t.Draft,text=draft.Trim();
            var files=t.Files.ToArray();
            if(text==""&&files.Length==0){Message(L.T("先输入要补充的内容或添加附件。","Type an update or attach a file."));return;}
            if(!FilesReady(t,files)||!ConfirmDestinationChange(t))return;

            var session=pipe;
            var target=new ProjectTarget(t,projects);
            var delivery=PrepareDelivery(t,null,text,true);
            bool submitted=false;
            t.Steering=true;Repaint();
            try{
                await CheckDestination(t,target,true);
                if(shutting)return;
                CheckDelivery(t,delivery);
                if(!FilesReady(t,files)){PauseQueue(t);return;}
                submitted=true;
                var pending=session.Call("turn/steer",delivery.Request,30000);
                Message(L.T("正在向当前任务补充消息…","Sending guidance to the current task…"));Repaint();
                var result=await pending;
                if(shutting)return;
                // Completion can arrive before the acknowledgement. Accept that
                // late acknowledgement only for the original turn and draft.
                ConfirmDelivery(t,delivery,result);
                AcceptDraft(t,delivery);
                if(t==active)Message(t.Live?L.T("补充消息已送达当前任务。","The current task received your update."):L.T("补充消息已送达，本轮已结束。","Update delivered. The turn has ended."));
            }
            catch(ProjectMismatch ex){SteerProblem(t,ex.Message);}
            catch(DeliveryHold ex){SteerProblem(t,ex.Message);}
            catch(RpcFault){
                SteerProblem(t,L.State("服务拒绝了补充消息，原轮次可能已结束。草稿已保留，不会自动重发。","Codex rejected the update. The turn may have ended. Your draft is safe. We won’t resend it."));
            }
            catch(Exception){
                if(submitted)MarkDeliveryUnknown(t,delivery);
                SteerProblem(t,submitted?L.State("未确认补充消息是否送达。草稿已保留，请在本轮结束后重新读取核对。","Delivery is unknown. Your draft is safe. Reload after this turn finishes to check."):
                    L.State("未能核对当前任务，补充消息未发送。","Couldn’t verify the task. Your update wasn’t sent."));
            }
            finally{
                t.Steering=false;
                if(!shutting){Repaint();ResumeAfterSteer(t);}
            }
        }

        private void SteerProblem(Chat t,string reason)
        {
            if(shutting)return;
            PauseQueue(t);
            if(t==active)Message(reason);
            else{
                t.Notice=L.State("请核对补充消息","Check delivery");
                t.Detail=reason;
            }
        }
    }
}
