-- Ejerce: multiplicador-acumulador con signo 6x6 -> 12 bits y acumulador de 16 bits con borrado (MAC pequeno sin DSP).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity mu_mac6x6 is
  port (
    clk   : in  std_logic;
    clear : in  std_logic;
    en    : in  std_logic;
    a     : in  signed(5 downto 0);
    b     : in  signed(5 downto 0);
    acc   : out signed(15 downto 0)
  );
end entity mu_mac6x6;

architecture rtl of mu_mac6x6 is
  signal sum : signed(15 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if clear = '1' then
        sum <= (others => '0');
      elsif en = '1' then
        sum <= sum + resize(a * b, 16);
      end if;
    end if;
  end process;

  acc <= sum;
end architecture rtl;
