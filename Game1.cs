using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MyVoxelGame.Camera;
using MyVoxelGame.Player;
using MyVoxelGame.Rendering;
using MyVoxelGame.World;

namespace MyVoxelGame
{
    public class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private ThirdPersonCamera _camera;
        private PlayerEntity _player;
        private ChunkManager _chunkManager;
        private VoxelRenderer _renderer;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
        }

        protected override void Initialize()
        {
            _player = new PlayerEntity(new Vector3(0, 3, 0));
            _camera = new ThirdPersonCamera(GraphicsDevice, _player);
            _player.SetCamera(_camera);
            _chunkManager = new ChunkManager();
            base.Initialize();
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            var atlas = Content.Load<Texture2D>("atlas");
            _renderer = new VoxelRenderer(GraphicsDevice, atlas);
        }

        protected override void Update(GameTime gameTime)
        {
            if (Keyboard.GetState().IsKeyDown(Keys.Escape))
                Exit();

            _player.Update(gameTime);
            _camera.Update(gameTime);
            _chunkManager.UpdateVisibleChunks(_player.Position);

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Color.CornflowerBlue);
            _renderer.DrawWorld(_chunkManager.VisibleChunks, _camera);
            base.Draw(gameTime);
        }
    }
}
