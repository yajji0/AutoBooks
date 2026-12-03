using Microsoft.AspNetCore.Mvc.ModelBinding;
using MongoDB.Bson;

namespace AutoBooks.Data
{
    public class ObjectIdModelBinderProvider : IModelBinderProvider
    {
        public IModelBinder? GetBinder(ModelBinderProviderContext context)
        {
            var type = context.Metadata.ModelType;
            return type == typeof(ObjectId) || type == typeof(ObjectId?)
                ? new ObjectIdModelBinder()
                : null;
        }
    }

    public class ObjectIdModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var value = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;

            if (string.IsNullOrWhiteSpace(value))
            {
                bindingContext.Result = bindingContext.ModelType == typeof(ObjectId?)
                    ? ModelBindingResult.Success(null)
                    : ModelBindingResult.Success(ObjectId.Empty);

                return Task.CompletedTask;
            }

            if (ObjectId.TryParse(value, out var id))
            {
                bindingContext.Result = ModelBindingResult.Success(id);
                return Task.CompletedTask;
            }

            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "That id is not valid.");
            return Task.CompletedTask;
        }
    }
}
