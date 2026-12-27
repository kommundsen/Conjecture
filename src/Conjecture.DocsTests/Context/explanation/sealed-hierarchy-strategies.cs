public class CircleStrategyProvider : IStrategyProvider<Circle>
{
    public Strategy<Circle> Create() => Strategy.Constant(new Circle());
}

public class RectangleStrategyProvider : IStrategyProvider<Rectangle>
{
    public Strategy<Rectangle> Create() => Strategy.Constant(new Rectangle());
}
