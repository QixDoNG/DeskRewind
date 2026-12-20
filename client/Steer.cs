using System;
using System.IO;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Steer addresses one existing turn. No model, effort or start parameters
        // are inherited from the controls for the next turn.
        private static Map SteerInput(Chat t,string text,string image)
        {
            if(t==null||String.IsNullOrWhiteSpace(t.Id)||t.New||String.IsNullOrWhiteSpace(t.Turn))
                throw new InvalidOperationException("Missing active turn");
            return new Map{
                {"threadId",t.Id},{"expectedTurnId",t.Turn},
                {"input",WithMentions(t,text,image).Get("input")}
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
            if(Pasting(t)){Message(L.T("正在处理粘贴的图片，请稍后再补充。","Wait for the image to load before steering the task."));return;}
            string draft=t.Draft,text=draft.Trim(),image=t.Image;
            if(text==""&&image==""){Message(L.T("先输入要补充的内容或附上一张图片。","Type an update or attach an image."));return;}
            if(image!=""&&!File.Exists(image)){Message(L.T("图片不可用，请重新选择。草稿已保留。","Image unavailable. Choose it again. Your draft is safe."));return;}

            var session=pipe;
            var request=SteerInput(t,text,image);
            string thread=t.Id,turn=t.Turn;
            t.Steering=true;
            try{
                var pending=session.Call("turn/steer",request,30000);
                Message(L.T("正在向当前任务补充消息…","Sending guidance to the current task…"));Repaint();
                var result=await pending;
                if(shutting)return;
                // Completion can arrive before the acknowledgement. Accept that
                // late acknowledgement only for the original turn and draft.
                if(pipe!=session||t.Id!=thread||result.S("turnId")!=turn||(t.Live&&t.Turn!=turn)){
                    SteerProblem(t,L.State("未确认补充消息所属轮次。已保留草稿，请核对记录，不会自动重发。","Couldn’t confirm which turn received your update. Your draft is safe. Check the chat before resending. We won’t retry automatically."));return;
                }
                if(image!=""&&t.Image==image){
                    SentSteerPaste(t);
                    if(!t.Live)FinishAttachment(t);
                }
                if(t.Draft==draft){
                    t.Draft="";t.Mentions.Clear();
                    if(t==active&&Draft.Text==draft){
                        editing=true;
                        try{Draft.Clear();}finally{editing=false;}
                    }
                }
                if(t==active)Message(t.Live?L.T("补充消息已送达当前任务。","The current task received your update."):L.T("补充消息已送达，本轮已结束。","Update delivered. The turn has ended."));
            }
            catch(RpcFault){
                SteerProblem(t,L.State("服务拒绝了补充消息，原轮次可能已结束。草稿已保留，不会自动重发。","Codex rejected the update. The turn may have ended. Your draft is safe. We won’t resend it."));
            }
            catch(TimeoutException){
                SteerProblem(t,L.State("补充消息确认超时，可能已送达。已保留草稿，请先核对记录，不会自动重发。","Timed out waiting for confirmation. Your update may have arrived. Check the chat before resending. Your draft is safe."));
            }
            catch(Exception){
                SteerProblem(t,L.State("未能确认补充消息是否送达。已保留草稿，请先核对记录，不会自动重发。","Couldn’t confirm delivery. Check the chat before resending. Your draft is safe. We won’t retry automatically."));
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
