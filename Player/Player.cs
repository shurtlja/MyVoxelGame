using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MyVoxelGame.Player
{
    public class PlayerEntity
    {
        public Vector3 Position;
        private float _speed = 5f;
        private Camera.ThirdPersonCamera _camera;

        public PlayerEntity(Vector3 startPos, Camera.ThirdPersonCamera camera = null)
        {
            Position = startPos;
            _camera = camera;
        }

        public void SetCamera(Camera.ThirdPersonCamera camera)
        {
            _camera = camera;
        }

        public void Update(GameTime gameTime)
        {
            var k = Keyboard.GetState();
            Vector3 move = Vector3.Zero;
            if (k.IsKeyDown(Keys.W)) move.Z += 1;  // Forward
            if (k.IsKeyDown(Keys.S)) move.Z -= 1;  // Backward
            if (k.IsKeyDown(Keys.A)) move.X -= 1;  // Strafe left
            if (k.IsKeyDown(Keys.D)) move.X += 1;  // Strafe right
            if (k.IsKeyDown(Keys.Space)) move.Y += 1; // Up
            if (k.IsKeyDown(Keys.LeftShift)) move.Y -= 1; // Down
            if (move != Vector3.Zero)
                move.Normalize();

            // Apply camera-relative movement if camera available
            if (_camera != null && move != Vector3.Zero)
            {
                // Camera is behind player at yaw=0, looking forward (at -Z).
                // Camera forward direction is: -sin(yaw), 0, -cos(yaw)
                // Player right direction is: cos(yaw), 0, -sin(yaw)
                // Combine: forward = -sin(yaw) * moveZ + cos(yaw) * moveX
                //          right   = cos(yaw) * moveZ - sin(yaw) * moveX
                float cosYaw = (float)System.Math.Cos(_camera.Yaw);
                float sinYaw = (float)System.Math.Sin(_camera.Yaw);
                
                Vector3 rotatedMove = new Vector3(
                    cosYaw * move.X - sinYaw * move.Z,
                    move.Y,
                    -sinYaw * move.X - cosYaw * move.Z
                );
                
                Position += rotatedMove * _speed * (float)gameTime.ElapsedGameTime.TotalSeconds;
            }
            else
            {
                Position += move * _speed * (float)gameTime.ElapsedGameTime.TotalSeconds;
            }
        }
    }
}
