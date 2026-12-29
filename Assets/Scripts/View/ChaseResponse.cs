using static System.MathF;

namespace SimGT
{
    // Camera-only angular lag, in degrees. Integrate the moving heading
    // across a frame instead of assuming it changed at the frame boundary.
    internal static class ChaseResponse
    {
        internal static float Offset(float prior,float turn,float dt,float speed,float amount)
        {
            if(dt<=0)return prior+turn;
            if(dt>.35f)return 0;
            float x=SMath.Sat(amount)*4;
            float tau=x<=1?.035f+.062f*x:x<=2?.097f+.066f*(x-1):
                x<=3?.163f+.063f*(x-2):.226f+.077f*(x-3);
            float capacity=x<=1?5+7.3f*x:x<=2?12.3f+5.9f*(x-1):18.2f+5.4f*(x-2);
            float loose=SMath.Sat(x-1);
            float moving=SMath.Smooth((Abs(speed)-1.4f)/9.6f);
            // A late, loose boom must not hide the exit of an S bend.
            // Release more quickly once rotation settles or reverses.
            float omega=turn/dt;
            float reverse=SMath.Smooth(-prior*omega/86f);
            float unwind=1-SMath.Smooth((Abs(omega)-2f)/16f);
            tau*=1-loose*(.38f*(1-moving)+moving*Max(.38f*reverse,.28f*unwind));
            capacity*=1-.43f*loose*(1-moving);
            float decay=Exp(-dt/tau);
            float error=prior*decay+omega*tau*(1-decay);
            return Max(-capacity,Min(capacity,error));
        }
    }
}
