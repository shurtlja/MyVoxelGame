using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MyVoxelGame.Player;

namespace MyVoxelGame.Camera
{
    public class ThirdPersonCamera
    {
        public Matrix View { get; private set; }
        public Matrix Projection { get; private set; }
        public float Yaw { get; private set; }
        private GraphicsDevice _device;
        private PlayerEntity _player;

        private float _distance = 6f;
        private float _minDistance = 1.5f;
        private float _pitch = 20f;
        private float _yaw = 0f;

        public ThirdPersonCamera(GraphicsDevice device, PlayerEntity player)
        {
            _device = device;
            _player = player;
            Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(70f),
                device.Viewport.AspectRatio, 0.1f, 1000f);
        }

        public void Update(GameTime gameTime)
        {
            var mouse = Mouse.GetState();
            int centerX = _device.Viewport.Width / 2;
            int centerY = _device.Viewport.Height / 2;
            
            _yaw -= (mouse.X - centerX) * 0.002f;
            _pitch -= (mouse.Y - centerY) * 0.002f;
            _pitch = MathHelper.Clamp(_pitch, -MathHelper.PiOver2, MathHelper.PiOver2);
            
            // Expose yaw for camera-relative movement
            Yaw = _yaw;
            
            // Recenter mouse to prevent continuous spin
            Mouse.SetPosition(centerX, centerY);

            Vector3 offset = Vector3.Transform(new Vector3(0, 2, _distance),
                Matrix.CreateFromYawPitchRoll(_yaw, _pitch, 0));
            Vector3 camPos = _player.Position + offset;
            View = Matrix.CreateLookAt(camPos, _player.Position + Vector3.Up * 1.5f, Vector3.Up);
        }
    }
}
