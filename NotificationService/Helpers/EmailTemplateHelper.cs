using NotificationService.Models;

namespace NotificationService.Helpers;

public static class EmailTemplateHelper
{
    private const decimal HourlyLaborRate = 500m; // Годинна ставка працівника

    public static string GetOrderEmailTemplate(Order order, bool isCustomer)
    {
        var statusColor = order.Status switch
        {
            OrderStatus.Completed => "#28a745",
            OrderStatus.Canceled => "#dc3545",
            OrderStatus.InProgress => "#007bff",
            OrderStatus.Pending => "#ffc107",
            _ => "#6c757d"
        };

        var statusText = order.Status switch
        {
            OrderStatus.Created => "Створено",
            OrderStatus.InProgress => "В процесі",
            OrderStatus.Pending => "Очікує",
            OrderStatus.Canceled => "Скасовано",
            OrderStatus.Completed => "Завершено",
            _ => order.Status.ToString()
        };

        var greeting = isCustomer ? $"Шановний {order.Customer.Username}," : "Шановний працівнику,";
        
        var statusBadge = $"<span style='background-color: {statusColor}; color: white; padding: 5px 15px; border-radius: 20px; font-weight: bold; display: inline-block;'>{statusText}</span>";
        
        var duration = order.EndDateUtc - order.StartDateUtc;
        var durationText = duration.TotalDays >= 1 
            ? $"{(int)duration.TotalDays} дн. {duration.Hours} год."
            : $"{duration.Hours} год. {duration.Minutes} хв.";

        var costSection = "";
        var feedbackSection = "";
        if (order.Status == OrderStatus.Completed)
        {
            costSection = $@"
                    <div style='background-color: #f8f9fa; padding: 15px; border-radius: 5px; margin-top: 20px; border-left: 4px solid #28a745;'>
                        <h3 style='margin-top: 0; color: #28a745;'>💰 Інформація про вартість</h3>
                        <p style='margin-bottom: 10px;'><strong>Ваше замовлення завершено!</strong></p>
                        <p style='margin-bottom: 5px;'>Для отримання детальної інформації про вартість замовлення, включаючи:</p>
                        <ul style='margin-top: 5px; padding-left: 20px;'>
                            <li>Вартість використаних деталей</li>
                            <li>Вартість робіт (трудомісткість операцій)</li>
                            <li>Загальна сума до сплати</li>
                        </ul>
                        <p style='margin-top: 10px; margin-bottom: 0;'><strong>Будь ласка, зв'яжіться з нами для отримання фінального рахунку.</strong></p>
                    </div>";
            
            if (isCustomer)
            {
                var feedbackUrl = $"http://localhost:4200/feedback/{order.Id}";
                feedbackSection = $@"
                    <div style='background-color: #e7f3ff; padding: 20px; border-radius: 5px; margin-top: 20px; border-left: 4px solid #007bff; text-align: center;'>
                        <h3 style='margin-top: 0; color: #007bff;'>⭐ Залиште відгук</h3>
                        <p style='margin-bottom: 15px;'>Ми були б вдячні, якщо ви залишите відгук про якість обслуговування та оцінку роботи наших працівників.</p>
                        <a href='{feedbackUrl}' style='display: inline-block; background-color: #007bff; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px; font-weight: bold;'>Залишити відгук</a>
                    </div>";
            }
        }

        var content = isCustomer
            ? $@"
                    <p>Ваше замовлення <strong>#{order.Id}</strong> було оновлено.</p>
                    <p style='font-size: 18px; margin: 15px 0;'>{statusBadge}</p>
                    <p><strong>Опис замовлення:</strong><br>{order.Description}</p>"
            : $@"
                    <p>Замовлення <strong>#{order.Id}</strong> було оновлено.</p>
                    <p style='font-size: 18px; margin: 15px 0;'>{statusBadge}</p>
                    <p><strong>Опис замовлення:</strong><br>{order.Description}</p>";

        return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <meta charset='UTF-8'>
            <style>
                body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background-color: #f4f4f4; padding: 20px; margin: 0; }}
                .container {{ max-width: 650px; margin: 0 auto; background: white; border-radius: 10px; box-shadow: 0 4px 6px rgba(0,0,0,0.1); overflow: hidden; }}
                .header {{ background: linear-gradient(135deg, #007bff 0%, #0056b3 100%); color: white; padding: 25px; text-align: center; }}
                .header h2 {{ margin: 0; font-size: 24px; }}
                .content {{ padding: 25px; }}
                .info-table {{ width: 100%; border-collapse: collapse; margin: 20px 0; }}
                .info-table th {{ background-color: #f8f9fa; text-align: left; padding: 12px; border: 1px solid #dee2e6; font-weight: 600; color: #495057; }}
                .info-table td {{ padding: 12px; border: 1px solid #dee2e6; color: #212529; }}
                .info-table tr:nth-child(even) {{ background-color: #f8f9fa; }}
                .footer {{ background-color: #f8f9fa; text-align: center; padding: 20px; font-size: 12px; color: #6c757d; border-top: 1px solid #dee2e6; }}
                .highlight {{ background-color: #fff3cd; padding: 10px; border-radius: 5px; border-left: 4px solid #ffc107; margin: 15px 0; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h2>📋 Оновлення Замовлення</h2>
                </div>
                <div class='content'>
                    <p>{greeting}</p>
                    {content}
                    <table class='info-table'>
                        <tr>
                            <th>Номер замовлення</th>
                            <td><strong>#{order.Id}</strong></td>
                        </tr>
                        <tr>
                            <th>Дата початку</th>
                            <td>{order.StartDateUtc:dd.MM.yyyy HH:mm}</td>
                        </tr>
                        <tr>
                            <th>Дата завершення</th>
                            <td>{order.EndDateUtc:dd.MM.yyyy HH:mm}</td>
                        </tr>
                        <tr>
                            <th>Тривалість</th>
                            <td>{durationText}</td>
                        </tr>
                        <tr>
                            <th>Контактний телефон</th>
                            <td>{order.Customer.Telephone ?? "Не вказано"}</td>
                        </tr>
                        <tr>
                            <th>Email</th>
                            <td>{order.Customer.Email}</td>
                        </tr>
                    </table>
                    {costSection}
                    {feedbackSection}
                </div>
                <div class='footer'>
                    <p><strong>Ваша Компанія</strong></p>
                    <p>© 2025 Всі права захищені</p>
                </div>
            </div>
        </body>
        </html>";
    }

    public static string GetOperationEmailTemplate(Operation operation)
    {
        var orderStatusColor = operation.Order.Status switch
        {
            OrderStatus.Completed => "#28a745",
            OrderStatus.Canceled => "#dc3545",
            OrderStatus.InProgress => "#007bff",
            OrderStatus.Pending => "#ffc107",
            _ => "#6c757d"
        };

        var orderStatusText = operation.Order.Status switch
        {
            OrderStatus.Created => "Створено",
            OrderStatus.InProgress => "В процесі",
            OrderStatus.Pending => "Очікує",
            OrderStatus.Canceled => "Скасовано",
            OrderStatus.Completed => "Завершено",
            _ => operation.Order.Status.ToString()
        };

        var laborCost = (decimal)operation.TimeSpent * HourlyLaborRate;
        var timeSpentFormatted = operation.TimeSpent switch
        {
            >= 1 => $"{operation.TimeSpent:F1} год.",
            _ => $"{(operation.TimeSpent * 60):F0} хв."
        };

        return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <meta charset='UTF-8'>
            <style>
                body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background-color: #f4f4f4; padding: 20px; margin: 0; }}
                .container {{ max-width: 650px; margin: 0 auto; background: white; border-radius: 10px; box-shadow: 0 4px 6px rgba(0,0,0,0.1); overflow: hidden; }}
                .header {{ background: linear-gradient(135deg, #28a745 0%, #20c997 100%); color: white; padding: 25px; text-align: center; }}
                .header h2 {{ margin: 0; font-size: 24px; }}
                .content {{ padding: 25px; }}
                .info-table {{ width: 100%; border-collapse: collapse; margin: 20px 0; }}
                .info-table th {{ background-color: #f8f9fa; text-align: left; padding: 12px; border: 1px solid #dee2e6; font-weight: 600; color: #495057; }}
                .info-table td {{ padding: 12px; border: 1px solid #dee2e6; color: #212529; }}
                .info-table tr:nth-child(even) {{ background-color: #f8f9fa; }}
                .footer {{ background-color: #f8f9fa; text-align: center; padding: 20px; font-size: 12px; color: #6c757d; border-top: 1px solid #dee2e6; }}
                .cost-box {{ background-color: #e7f3ff; padding: 15px; border-radius: 5px; margin-top: 15px; border-left: 4px solid #007bff; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h2>🔧 Оновлення Операції</h2>
                </div>
                <div class='content'>
                    <p>Шановний <strong>{operation.Employee.Username}</strong>,</p>
                    <p>Операція <strong>#{operation.Id}</strong> в замовленні <strong>#{operation.Order.Id}</strong> була оновлена.</p>
                    
                    <h3 style='color: #495057; margin-top: 25px; margin-bottom: 15px;'>📝 Деталі операції</h3>
                    <table class='info-table'>
                        <tr>
                            <th>ID операції</th>
                            <td><strong>#{operation.Id}</strong></td>
                        </tr>
                        <tr>
                            <th>Опис</th>
                            <td>{operation.Description}</td>
                        </tr>
                        <tr>
                            <th>Дата початку</th>
                            <td>{operation.StartDateUtc:dd.MM.yyyy HH:mm}</td>
                        </tr>
                        <tr>
                            <th>Витрачений час</th>
                            <td><strong>{timeSpentFormatted}</strong></td>
                        </tr>
                        <tr>
                            <th>Орієнтовна вартість робіт</th>
                            <td><strong style='color: #28a745; font-size: 16px;'>{laborCost:F2} грн</strong> <span style='color: #6c757d; font-size: 12px;'>({HourlyLaborRate} грн/год × {operation.TimeSpent:F1} год.)</span></td>
                        </tr>
                    </table>

                    <h3 style='color: #495057; margin-top: 25px; margin-bottom: 15px;'>📦 Інформація про замовлення</h3>
                    <table class='info-table'>
                        <tr>
                            <th>Номер замовлення</th>
                            <td><strong>#{operation.Order.Id}</strong></td>
                        </tr>
                        <tr>
                            <th>Опис замовлення</th>
                            <td>{operation.Order.Description}</td>
                        </tr>
                        <tr>
                            <th>Статус замовлення</th>
                            <td><span style='background-color: {orderStatusColor}; color: white; padding: 5px 15px; border-radius: 20px; font-weight: bold; display: inline-block;'>{orderStatusText}</span></td>
                        </tr>
                        <tr>
                            <th>Дата початку замовлення</th>
                            <td>{operation.Order.StartDateUtc:dd.MM.yyyy HH:mm}</td>
                        </tr>
                        <tr>
                            <th>Планова дата завершення</th>
                            <td>{operation.Order.EndDateUtc:dd.MM.yyyy HH:mm}</td>
                        </tr>
                    </table>

                    <h3 style='color: #495057; margin-top: 25px; margin-bottom: 15px;'>👤 Інформація про клієнта</h3>
                    <table class='info-table'>
                        <tr>
                            <th>Ім'я клієнта</th>
                            <td>{operation.Order.Customer.Username}</td>
                        </tr>
                        <tr>
                            <th>Email</th>
                            <td>{operation.Order.Customer.Email}</td>
                        </tr>
                        <tr>
                            <th>Телефон</th>
                            <td>{operation.Order.Customer.Telephone ?? "Не вказано"}</td>
                        </tr>
                    </table>

                    {(operation.Order.Status == OrderStatus.Completed ? $@"
                    <div class='cost-box'>
                        <h4 style='margin-top: 0; color: #007bff;'>💰 Замовлення завершено</h4>
                        <p style='margin-bottom: 5px;'>Це замовлення було успішно завершено. Загальна вартість включає:</p>
                        <ul style='margin-top: 5px; padding-left: 20px;'>
                            <li>Вартість використаних деталей</li>
                            <li>Вартість всіх виконаних операцій</li>
                            <li>Загальна сума до сплати</li>
                        </ul>
                    </div>" : "")}
                </div>
                <div class='footer'>
                    <p><strong>Ваша Компанія</strong></p>
                    <p>© 2025 Всі права захищені</p>
                </div>
            </div>
        </body>
        </html>";
    }
}